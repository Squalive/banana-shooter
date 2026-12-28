using DitzelGames.FastIK;
using Multiplayer.Entity.Client;
using UnityEngine;
using Weapon;

namespace PlayerCameraController
{
    // A presentation-only copy of the avatar. The weapon holder and hands are
    // children of the animated rig, so no network, movement or damage code is needed.
    internal sealed class KillcamActor
    {
        private readonly GameObject _root;
        private readonly Animator _animator;
        private readonly Transform _spine;
        private readonly Transform _holder;
        private readonly MultiplayerWeapon[] _weapons;
        private readonly FastIKFabric[] _hands;
        private readonly Transform _left;
        private MultiplayerWeapon _gun;
        private int _index = -1;
        private float _recoil;
        private bool _alternate;
        private readonly Renderer[] _renderers;
        private bool _firstPerson;

        public Transform Root => _root.transform;
        public Transform Muzzle { get; private set; }
        public bool CanTrace => _gun && Muzzle && (_gun.Type == Firearms.WeaponType.Gun ||
            _gun.Type == Firearms.WeaponType.LaserGun);

        public KillcamActor(ClientPlayer template, string name)
        {
            _root = new GameObject(name);
            _root.SetActive(false);
            _animator = Object.Instantiate(template.animator, Root, false);
            _animator.fireEvents = false;
            _animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Match by sibling index because some bones and gun meshes share names.
            Transform CopyOf(Transform source)
            {
                if (source == template.animator.transform) return _animator.transform;
                return CopyOf(source.parent).GetChild(source.GetSiblingIndex());
            }

            _spine = CopyOf(template.spine);
            _holder = CopyOf(template.playerState.weaponHolder);
            _left = CopyOf(template.leftHandTarget.transform);
            _hands = _root.GetComponentsInChildren<FastIKFabric>(true);
            foreach (var script in _root.GetComponentsInChildren<MonoBehaviour>(true))
                if (script) script.enabled = false;
            foreach (var collider in _root.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (var source in _root.GetComponentsInChildren<AudioSource>(true))
                source.enabled = false;
            _renderers = _root.GetComponentsInChildren<Renderer>(true);
            foreach (var mesh in _renderers)
                mesh.gameObject.layer = 0;
            foreach (var effect in _root.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = effect.main;
                main.playOnAwake = false;
                main.useUnscaledTime = true;
            }

            var originals = template.playerState.weapons;
            _weapons = new MultiplayerWeapon[originals.Count];
            for (int i = 0; i < originals.Count; i++)
            {
                var original = originals[i];
                if (!original || !original.transform.IsChildOf(template.animator.transform)) continue;
                var gun = CopyOf(original.transform).GetComponent<MultiplayerWeapon>();
                _weapons[i] = gun;
                gun.gameObject.SetActive(false);
            }
            _root.SetActive(true);
        }

        public void SetFirstPerson(bool first)
        {
            if (_firstPerson == first) return;
            _firstPerson = first;
            foreach (var renderer in _renderers)
                if (renderer && !renderer.transform.IsChildOf(_holder)) renderer.forceRenderingOff = first;
        }

        public void SetScoped(bool scoped)
        {
            if (_gun && _gun.gameObject.activeSelf == scoped) _gun.gameObject.SetActive(!scoped);
        }

        public void Equip(int index)
        {
            if (index == _index) return;
            _index = index;
            if (_gun) _gun.gameObject.SetActive(false);
            _gun = index >= 0 && index < _weapons.Length ? _weapons[index] : null;
            Muzzle = null;
            if (_gun)
            {
                for (int i = 0; i < _gun.skins.Count; i++)
                    if (_gun.skins[i]) _gun.skins[i].SetActive(i == 0);
                _gun.gameObject.SetActive(true);
                Muzzle = _gun.dual ? _gun.rTip : _gun.tip;
            }
            foreach (var hand in _hands)
            {
                var grip = _gun ? (hand.Target == _left ? _gun.leftHand : _gun.rightHand) : null;
                hand.enabled = grip != null;
                if (!grip) continue;
                hand.Target.SetParent(grip, false);
                hand.Target.localPosition = Vector3.zero;
                hand.Target.localRotation = Quaternion.identity;
            }
        }

        public void Fire()
        {
            if (!_gun || _gun.Type == Firearms.WeaponType.Knife) return;
            _recoil = 1;
            var flash = _gun.particleSystem;
            if (_gun.dual)
            {
                _alternate = !_alternate;
                Muzzle = _alternate ? _gun.rTip : _gun.lTip;
                flash = _alternate ? _gun.rPart : _gun.lPart;
            }
            if (flash && flash.gameObject.activeInHierarchy) flash.Play();
        }

        public void Pose(Vector3 center, Quaternion facing, float pitch, Vector3 motion,
            bool grounded, bool crouching, bool freeze, Vector3 aim)
        {
            Root.SetPositionAndRotation(center, facing);
            _animator.SetFloat("X", Mathf.Clamp(motion.x / 6f, -1f, 1f));
            _animator.SetFloat("Y", Mathf.Clamp(motion.z / 6f, -1f, 1f));
            _animator.SetBool("Jump", !grounded);
            _animator.SetBool("Crouch", crouching);
            _animator.speed = freeze ? 0 : 1;
            _spine.localRotation = Quaternion.Euler(pitch, 0, 0);
            if (_gun && (aim - _holder.position).sqrMagnitude > 0.001f)
            {
                _holder.rotation = Quaternion.LookRotation(aim - _holder.position) *
                    Quaternion.Euler(-7f * _recoil, 0, 0);
                _recoil = Mathf.MoveTowards(_recoil, 0, Time.unscaledDeltaTime * 6f);
            }
        }

        public void Dispose()
        {
            if (!_root) return;
            _root.SetActive(false);
            Object.Destroy(_root);
        }
    }
}
