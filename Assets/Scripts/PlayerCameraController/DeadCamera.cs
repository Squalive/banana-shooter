using System.Collections.Generic;
using Menu;
using Movement;
using Multiplayer;
using Multiplayer.Entity.Client;
using UnityEngine;

namespace PlayerCameraController
{
    [DefaultExecutionOrder(100)]
    public class DeadCamera : MonoBehaviour
    {
        private static DeadCamera _instance;

        public static DeadCamera GetInstance()
        {
            return _instance;
        }

        private void Awake()
        {
            _instance = this;
            _recorder = gameObject.AddComponent<KillcamRecorder>();
        }

        private KillcamRecorder _recorder;

        internal void LocalKill(ulong victim)
        {
            if (_recorder && _recorder.isActiveAndEnabled) _recorder.OnKill(victim);
        }

        [SerializeField] private Transform deadCameraTransform;
        [SerializeField] private Material tracerMaterial;
        private LineRenderer _tracer;

        internal readonly struct Frame
        {
            public readonly Vector3 Eye;
            public readonly Quaternion Aim;
            public readonly Vector3 Body;
            public readonly Quaternion Facing;
            public readonly Vector3 Movement;
            public readonly bool Grounded;
            public readonly bool Crouching;
            public readonly float Pitch;

            public readonly Vector3 Shooter, ShooterMotion;
            public readonly Quaternion ShooterYaw;
            public readonly bool ShooterGrounded, ShooterCrouch, Aiming;
            public readonly int Weapon, VictimWeapon;
            public readonly uint Shots;

            public Frame(ClientPlayer killer, ClientPlayer victim)
            {
                Eye = killer.head.position;
                Aim = killer.head.rotation;
                Shooter = killer.orientation.position;
                ShooterYaw = killer.orientation.rotation;
                ShooterMotion = Quaternion.Inverse(ShooterYaw) * killer.playerState.GetVelocity();
                ShooterGrounded = killer.playerState.Grounded;
                ShooterCrouch = killer.playerState.IsCrouching;
                var gun = killer.playerState.WeaponManager?.CurrentWeapon;
                Weapon = gun ? killer.playerState.weapons.IndexOf(gun) : -1;
                var localGun = global::Weapon.WeaponManager.Instance ? global::Weapon.WeaponManager.Instance.CurrentWeapon : null;
                VictimWeapon = localGun ? localGun.weaponIndex : -1;
                Shots = killer.KillcamShots;
                Aiming = killer.playerState.Aiming;
                var motor = PlayerMovement.Instance;
                Crouching = motor && motor.IsCrouching();
                Grounded = !motor || motor.IsGrounded();
                Pitch = motor ? motor.XRotation : 0;
                // Match the crouch offset applied to remote avatars in ClientPlayer.
                Body = victim.player.transform.position + (Crouching ? Vector3.up * 0.25f : Vector3.zero);
                Facing = victim.orientation.rotation;
                Movement = Quaternion.Inverse(Facing) * victim.player.velocity;
            }
        }

        private KillcamHistory<Frame> _clip;
        private double _startTime, _hitTime;
        private Frame _impactPose;
        private ClientPlayer _attacker;
        private bool _fatalAim, _scoped, _sniper;
        private float _originalFov;
        private double _elapsed;
        private double _duration;
        private Vector3 _victim;
        private KillcamActor _shooter, _target;
        private uint? _shots;
        private int _fatalWeapon;
        private bool _headshot, _impacted;
        private Vector3 _hit;
        private Camera _camera;
        private int _originalMask;
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private readonly List<Renderer> _renderers = new List<Renderer>();
        private double _followAt;
        private bool _following;
        private ClientPlayer _recordingFor;

        // Apply the recorded world pose after MoveCamera moves the parent rig.
        private void LateUpdate()
        {
            var local = ClientPlayer.LocalPlayer;
            if (_clip != null)
            {
                if (!local || !local.Dead || local.specting || !_camera)
                {
                    ResetCamera();
                    return;
                }

                _elapsed = Time.unscaledTimeAsDouble - _startTime;
                // Keep the death timestamp fixed while appending the attacker's follow-through.
                double now = Time.unscaledTimeAsDouble;
                if (_attacker && (_attacker.Dead || _attacker.specting || !_attacker.head ||
                    _elapsed > 1.1 || now - _clip.End > 0.25)) _attacker = null;
                if (_attacker) _clip.Record(now, new Frame(_attacker, local));
                double time = _hitTime - _duration + _elapsed;
                float t = _clip.Read(time, out var a, out var b);
                PlayFrame(a, b, t, (float)(_elapsed - _duration));
                return;
            }

            if (local && !local.Dead && !local.specting && local.head)
            {
                foreach (var remote in ClientPlayer.list.Values)
                {
                    if (!remote || remote.IsLocal || remote.Dead || remote.specting || !remote.head) continue;
                    if (_recordingFor != local || remote.KillcamTrack == null)
                        remote.KillcamTrack = new KillcamHistory<Frame>();
                    remote.KillcamTrack.Record(Time.unscaledTimeAsDouble, new Frame(remote, local));
                }
                _recordingFor = local;
            }

            if (_following && Time.timeAsDouble >= _followAt)
            {
                if (target != null)
                    targetPos = target.position;
                if (Vector3.Distance(deadCameraTransform.position, targetPos) > 1f)
                {
                    deadCameraTransform.position = Vector3.Slerp(deadCameraTransform.position, targetPos + _offset, Time.unscaledDeltaTime * 10f);
                }

                LookAtTarget();
            }
        }

        internal bool TryReplay(ClientPlayer killer, ClientPlayer victim, ushort weapon, bool headshot, bool aiming)
        {
            var track = killer.KillcamTrack;
            if (_recordingFor != victim || killer.Dead || killer.specting || track == null ||
                !killer.head || !victim.head || !MoveCamera.Instance || !MoveCamera.Instance.cam) return false;

            var finalPose = new Frame(killer, victim);
            track.Record(Time.unscaledTimeAsDouble, finalPose, true);
            if (!track.Ready) return false;

            ResetCamera();
            var template = NetworkManager.Instance.PlayerPrefab.GetComponent<ClientPlayer>();
            if (!template || !template.animator || !template.spine ||
                !template.spine.IsChildOf(template.animator.transform)) return false;
            CreateActors(template);
            _fatalWeapon = weapon < template.playerState.weapons.Count ? weapon : -1;
            _headshot = headshot;
            if (GameUIManager.Instance) GameUIManager.Instance.gameScene.SetActive(false);
            killer.KillcamTrack = null;
            _clip = track;
            _attacker = killer;
            _hitTime = track.End;
            _impactPose = finalPose;
            _fatalAim = aiming;
            // Reserve the last part of the existing respawn window for the impact and fall.
            _duration = System.Math.Min(2.5, track.End - track.Start);
            _recorder.Begin(killer.playerState.SteamId);
            _startTime = Time.unscaledTimeAsDouble;
            _elapsed = 0;
            _camera = MoveCamera.Instance.cam;
            _originalMask = _camera.cullingMask;
            _originalFov = _camera.fieldOfView;
            // Keep live bodies out of the historical view without moving network objects.
            _camera.cullingMask &= ~LayerMask.GetMask("ClientPlayer", "HitPlayer", "RagDoll", "Teamer");
            // Some skins on ClientPlayer.prefab share the Default layer with map geometry.
            foreach (var remote in ClientPlayer.list.Values)
            {
                if (!remote || remote.IsLocal || !remote.playerState || !remote.playerState.model) continue;
                remote.playerState.model.GetComponentsInChildren(true, _renderers);
                foreach (var mesh in _renderers)
                {
                    if (!mesh || mesh.forceRenderingOff || mesh.gameObject.layer != 0) continue;
                    mesh.forceRenderingOff = true;
                    _hidden.Add(mesh);
                }
            }
            _renderers.Clear();
            return true;
        }

        private void CreateActors(ClientPlayer template)
        {
            _shooter = new KillcamActor(template, "Killcam attacker");
            _target = new KillcamActor(template, "Killcam victim");
        }

        private void PlayFrame(Frame a, Frame b, float t, float sinceHit)
        {
            var pose = t < 0.5f ? a : b;
            bool impact = sinceHit >= 0;
            var eye = Vector3.Lerp(a.Eye, b.Eye, t);
            var aim = Quaternion.Slerp(a.Aim, b.Aim, t);
            var victimPose = impact && _clip != null ? _impactPose : pose;
            var center = impact && _clip != null ? victimPose.Body : Vector3.Lerp(a.Body, b.Body, t);
            var facing = impact && _clip != null ? victimPose.Facing : Quaternion.Slerp(a.Facing, b.Facing, t);
            var origin = Vector3.Lerp(a.Shooter, b.Shooter, t);
            var hit = center + Vector3.up * (_headshot ? (victimPose.Crouching ? 0.65f : 1.12f) : 0.3f);
            float focus = Mathf.SmoothStep(0, 1, (sinceHit + 0.45f) / 0.45f);
            focus *= 1 - Mathf.SmoothStep(0, 1, sinceHit / 0.25f);
            var forward = aim * Vector3.forward;
            var toHit = hit - eye;
            if (toHit.sqrMagnitude > 0.01f)
                forward = Vector3.Slerp(forward, toHit.normalized, focus).normalized;
            var yaw = Quaternion.Slerp(a.ShooterYaw, b.ShooterYaw, t);
            if (Vector3.ProjectOnPlane(forward, Vector3.up).sqrMagnitude > 0.001f)
                yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, Vector3.up));

            // The reliable death event can arrive before the unreliable final firing pose.
            // Show that shot once even if the shoot packet is missing or arrived out of order.
            bool fatalShot = sinceHit >= -0.04f && sinceHit <= 0.09f;
            int weapon = fatalShot ? _fatalWeapon : pose.Weapon;
            _sniper = weapon == 2 || weapon == 15;
            _scoped = _sniper && (fatalShot ? _fatalAim : pose.Aiming);
            _shooter.Equip(weapon);
            if (impact && !_impacted)
            {
                _impacted = true;
                _shooter.Fire();
            }
            else if (Mathf.Abs(sinceHit) > 0.09f && _shots.HasValue && pose.Shots != _shots.Value)
                _shooter.Fire();
            _shots = pose.Shots;
            _shooter.Pose(origin, yaw, -Mathf.Asin(Mathf.Clamp(forward.y, -1, 1)) * Mathf.Rad2Deg,
                Vector3.Lerp(a.ShooterMotion, b.ShooterMotion, t), pose.ShooterGrounded, pose.ShooterCrouch,
                false, Vector3.Lerp(eye + forward * 5, hit, focus));
            if (impact && _shooter.CanTrace && tracerMaterial)
            {
                if (!_tracer)
                {
                    _tracer = _shooter.Root.gameObject.AddComponent<LineRenderer>();
                    _tracer.sharedMaterial = tracerMaterial;
                    _tracer.useWorldSpace = true;
                    _tracer.positionCount = 2;
                    _tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _tracer.SetPosition(0, _shooter.Muzzle.position);
                    _tracer.SetPosition(1, hit);
                }
                _tracer.widthMultiplier = 0.035f * Mathf.Clamp01(1 - sinceHit / 0.18f);
                _tracer.enabled = sinceHit < 0.18f;
            }

            // Local weapons are already cleared by the death handler at the final sample.
            if (!impact) _target.Equip(pose.VictimWeapon);
            _target.Pose(center, facing, Mathf.Lerp(a.Pitch, b.Pitch, t), Vector3.Lerp(a.Movement, b.Movement, t),
                victimPose.Grounded, victimPose.Crouching, impact, center + Vector3.up + facing * Vector3.forward * 5);
            if (impact) Fall(center, facing, _clip != null ? _impactPose.Shooter : origin, victimPose.Crouching, sinceHit);
            _victim = _target.Root.position + Vector3.up * (victimPose.Crouching ? 1.1f : 1.65f);
            _hit = hit;
            if (_recorder) _recorder.Playback(sinceHit);
            bool first = _recorder && _recorder.FirstPerson;
            _shooter.SetFirstPerson(first);
            bool zoom = first && _scoped;
            _shooter.SetScoped(zoom);
            if (_camera)
            {
                _camera.fieldOfView = zoom ? 30f : _originalFov;
                if (GameUIManager.Instance && GameUIManager.Instance.scope)
                    GameUIManager.Instance.scope.SetActive(zoom);
            }
            if (first) deadCameraTransform.SetPositionAndRotation(eye, aim);
            else PlaceCamera(eye, yaw, forward, hit, focus, sinceHit);
        }

        private void Fall(Vector3 center, Quaternion facing, Vector3 shooter, bool crouching, float seconds)
        {
            Vector3 away = Vector3.ProjectOnPlane(center - shooter, Vector3.up).normalized;
            if (away.sqrMagnitude < 0.01f) away = -(facing * Vector3.forward);
            float height = crouching ? 1.05f : 1.45f;
            float fraction = Mathf.Clamp01(seconds / 0.68f);
            float angle = 90 * fraction * fraction;
            var tilt = Quaternion.AngleAxis(angle, Vector3.Cross(Vector3.up, away));
            // Pivot at the feet and keep the torso above the floor at the end of the fall.
            var position = center + (tilt * Vector3.up - Vector3.up) * height + Vector3.up * (0.28f * fraction);
            // Continue falling from airborne hits, and settle on the map rather than
            // at an assumed floor height when the victim was jumping or on stairs.
            if (Physics.Raycast(position + Vector3.up * (center.y - position.y + 0.5f), Vector3.down,
                out var floor, 50f, 1 << 3, QueryTriggerInteraction.Ignore))
            {
                float correction = floor.point.y + height - center.y;
                position.y += Mathf.Max(correction * fraction, -9.81f * seconds * seconds);
            }
            _target.Root.SetPositionAndRotation(position, tilt * facing);
        }

        private void PlaceCamera(Vector3 eye, Quaternion yaw, Vector3 forward, Vector3 hit, float focus, float seconds)
        {
            // Offset sideways enough to see the barrel past the attacker's shoulder.
            float settle = Mathf.SmoothStep(0, 1, seconds / 0.8f);
            Vector3 offset = yaw * new Vector3(2.9f + settle * 0.45f, 0.85f, -3.6f);
            if (Physics.SphereCast(eye, 0.18f, offset.normalized, out var wall, offset.magnitude,
                1 << 3, QueryTriggerInteraction.Ignore))
                offset = offset.normalized * Mathf.Max(0.05f, wall.distance - 0.04f);
            Vector3 position = eye + offset;
            Vector3 near = eye - Vector3.up * 0.95f;
            Vector3 far = Vector3.Lerp(eye + forward * 9, hit - Vector3.up * settle, focus);
            Vector3 view = Vector3.Slerp((near - position).normalized, (far - position).normalized, 0.58f);
            if (view.sqrMagnitude > 0.001f)
                deadCameraTransform.SetPositionAndRotation(position, Quaternion.LookRotation(view));
        }

        private void OnGUI()
        {
            if (_clip == null || !_camera || Event.current.type != EventType.Repaint) return;
            bool footage = _recorder && _recorder.DrawView();
            bool sniperKill = _elapsed >= _duration && (_fatalWeapon == 2 || _fatalWeapon == 15);
            if (_sniper || sniperKill)
            {
                string live = _sniper ? (_scoped ? "SCOPED" : "UNSCOPED") : "";
                string shot = sniperKill ? (_fatalAim ? "SCOPED KILL" : "NO-SCOPE KILL") : "";
                string label = sniperKill && _sniper ? $"{live}    /    {shot}" : live + shot;
                GUI.Box(new Rect(Screen.width * 0.5f - 128, 3, 256, 21), label);
            }
            if (footage) return;
            var oldColor = GUI.color;
            float x = Screen.width * 0.5f;
            bool impact = _elapsed >= _duration;
            var accent = impact ? new Color(1f, 0.27f, 0.19f) : new Color(1f, 0.84f, 0.15f);
            GUI.color = new Color(0, 0, 0, 0.75f);
            Bar(x - 100, 24, 200, 32);
            GUI.color = Color.white;
            GUI.Label(new Rect(x - 100, 24, 200, 32), impact ? "KILLCAM   /   IMPACT" : "KILLCAM   /   REPLAY", GUI.skin.box);
            GUI.color = accent;
            Bar(x - 100, 56, 200 * Mathf.Clamp01((float)(_elapsed / _duration)), 3);

            Vector3 point = _camera.WorldToScreenPoint(_victim);
            if (!impact && point.z > 0)
            {
                float top = Screen.height - point.y;
                GUI.Box(new Rect(point.x - 24, top - 36, 48, 22), "YOU");
                Bar(point.x - 4, top - 12, 8, 3);
                Bar(point.x - 2, top - 9, 4, 4);
            }
            var at = _camera.WorldToScreenPoint(_hit);
            if (impact && at.z > 0 && _elapsed - _duration < 0.32)
            {
                float y = Screen.height - at.y;
                float spread = 6 + 35 * (float)(_elapsed - _duration);
                Bar(at.x - spread - 9, y - 1, 9, 3);
                Bar(at.x + spread, y - 1, 9, 3);
                Bar(at.x - 1, y - spread - 9, 3, 9);
                Bar(at.x - 1, y + spread, 3, 9);
            }
            GUI.color = oldColor;
        }

        private static void Bar(float x, float y, float width, float height)
        {
            GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
        }

        private Vector3 _offset;
        public void Dead(Vector3 pos, Vector3 offset, Transform head = null)
        {
            ResetCamera();
            if (GameUIManager.Instance)
            {
                GameUIManager.Instance.gameScene.SetActive(false);
            }
            _offset = offset;
            targetPos = pos;
            deadCameraTransform.localPosition = new Vector3(0, -2, -5);
            LookAtTarget();
            target = head;
            _following = true;
            _followAt = Time.timeAsDouble + 1;
        }

        private Vector3 targetPos;

        private Transform target;
        private void LookAtTarget()
        {
            Vector3 direction = targetPos + _offset - deadCameraTransform.position;
            if (direction.sqrMagnitude > 0.0001f)
                deadCameraTransform.rotation = Quaternion.LookRotation(direction);
        }

        public void Respawn()
        {
            ResetCamera();
            if (GameUIManager.Instance) GameUIManager.Instance.gameScene.SetActive(true);
        }

        private void OnDisable()
        {
            ResetCamera();
        }

        private void ResetCamera()
        {
            if (_clip != null && _recorder) _recorder.End();
            _shooter?.Dispose();
            _target?.Dispose();
            _shooter = _target = null;
            _tracer = null;
            _shots = null;
            _impacted = false;
            foreach (var mesh in _hidden)
            {
                if (mesh) mesh.forceRenderingOff = false;
            }
            _hidden.Clear();
            _attacker = null;
            if (_camera)
            {
                _camera.cullingMask = _originalMask;
                _camera.fieldOfView = _originalFov;
                if (GameUIManager.Instance && GameUIManager.Instance.scope)
                    GameUIManager.Instance.scope.SetActive(false);
            }
            _camera = null;
            _clip = null;
            _recordingFor = null;
            _following = false;
            target = null;
            if (!deadCameraTransform) return;
            deadCameraTransform.localRotation = Quaternion.identity;
            deadCameraTransform.localPosition = Vector3.zero;
        }
    }
}
