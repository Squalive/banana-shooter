using System;
using System.Linq;
using System.Reflection;
using DitzelGames.FastIK;
using Multiplayer.Entity.Client;
using Weapon;
using PlayerCameraController;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CheckKillcamVisuals
{
    public static void CheckPickupEffects()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run in Unity batch mode.");
        var previous = Manager.PrefabManager.Instance;
        var root = new GameObject("Pickup check");
        try
        {
            var pickup = root.AddComponent<Multiplayer.Client.ClientCollectable>();
            var play = pickup.GetType().GetMethod("PlayOptionalEffect", BindingFlags.Instance | BindingFlags.NonPublic);
            var manager = root.AddComponent<Manager.PrefabManager>();
            Manager.PrefabManager.Instance = manager;
            foreach (string name in new[] { "FX_Fireworks_Red_Small", "FX_Fireworks_Blue_Small", "robotHIt2" })
                play.Invoke(pickup, new object[] { name });
            var template = new GameObject("FX_Fireworks_Red_Small");
            template.transform.parent = root.transform;
            manager.objets.Add(template);
            manager.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, null);
            play.Invoke(pickup, new object[] { template.name });
            var clone = GameObject.Find(template.name + "(Clone)");
            if (!clone) throw new Exception("Present effect did not spawn");
            Object.DestroyImmediate(clone);
            Manager.PrefabManager.Instance = null;
            play.Invoke(pickup, new object[] { template.name });
            Debug.Log("Pickup effects passed with missing and present prefabs and absent manager.");
        }
        finally
        {
            Object.DestroyImmediate(root);
            Manager.PrefabManager.Instance = previous;
        }
    }

    public static void Check()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run this check in Unity batch mode.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Multiplayer/ClientPlayer.prefab").GetComponent<ClientPlayer>();
        var camera = new GameObject("Test camera").AddComponent<Camera>();
        var replay = camera.gameObject.AddComponent<DeadCamera>();
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        typeof(DeadCamera).GetMethod("CreateActors", flags).Invoke(replay, new object[] { template });
        var body = GameObject.Find("Killcam victim");
        var anim = body.GetComponentInChildren<Animator>();
        anim.Rebind();
        anim.Update(0.1f);
        var meshes = body.GetComponentsInChildren<SkinnedMeshRenderer>().Where(m => m.enabled && m.sharedMesh && !m.forceRenderingOff && m.gameObject.layer == 0).ToArray();
        if (meshes.Length == 0 || body.GetComponentsInChildren<Collider>().Any(c => c.enabled) ||
            body.GetComponentsInChildren<MonoBehaviour>().Any(b => b && b.enabled))
            throw new Exception("Invalid replay model");
        Debug.Log($"Replay checks: {meshes.Length} visible meshes, {string.Join(", ", meshes.Select(m => m.name))}");
        var shooter = GameObject.Find("Killcam attacker");
        var shooterAnimator = shooter.GetComponentInChildren<Animator>();
        shooterAnimator.Rebind();
        shooterAnimator.Update(0.1f);
        var hands = shooter.GetComponentsInChildren<FastIKFabric>();
        foreach (var hand in hands) typeof(FastIKFabric).GetMethod("Awake", flags).Invoke(hand, null);

        var fixtures = new GameObject("Fixtures");
        fixtures.SetActive(false);
        var killer = Object.Instantiate(template, fixtures.transform);
        var victim = Object.Instantiate(template, fixtures.transform);
        victim.transform.SetPositionAndRotation(new Vector3(0, 0, 7), Quaternion.Euler(0, 180, 0));
        var state = killer.playerState;
        state.Grounded = true;
        state.WeaponManager = new PlayerWeaponManager(false, state.weapons, null, null, null, state,
            null, null, state.weaponHolder, killer.head);
        int index = state.weapons.FindIndex(g => g && g.name == "M4 Carbine");
        if (index < 0) throw new Exception("Missing test rifle");
        state.WeaponManager.CurrentWeapon = state.weapons[index];
        var frame = Activator.CreateInstance(typeof(DeadCamera).GetNestedType("Frame", BindingFlags.NonPublic), killer, victim);
        typeof(DeadCamera).GetField("deadCameraTransform", flags).SetValue(replay, camera.transform);
        typeof(DeadCamera).GetField("tracerMaterial", flags).SetValue(replay,
            AssetDatabase.LoadAssetAtPath<Material>("Assets/Artwork/Mat/BulletGlow.mat"));
        typeof(DeadCamera).GetField("_fatalWeapon", flags).SetValue(replay, index);
        void Step(float sinceHit)
        {
            typeof(DeadCamera).GetMethod("PlayFrame", flags).Invoke(replay, new[] { frame, frame, 0f, sinceHit });
            foreach (var hand in hands) typeof(FastIKFabric).GetMethod("LateUpdate", flags).Invoke(hand, null);
        }
        Step(-1f);
        var rifle = shooter.GetComponentsInChildren<MultiplayerWeapon>().Single();
        if (rifle.name != "M4 Carbine" || !rifle.GetComponentsInChildren<Renderer>().Any(r => r.enabled) ||
            hands.Length != 2 || hands.Any(h => !h.enabled) || shooter.GetComponentsInChildren<Collider>().Any(c => c.enabled))
            throw new Exception("Invalid replay rifle or hands");
        Debug.Log($"Replay gun: {rifle.name}, tip {rifle.tip.position}, shooter {shooter.transform.position}, victim {body.transform.position}");
        camera.cullingMask = 1440677567 & ~LayerMask.GetMask("ClientPlayer","HitPlayer","RagDoll","Teamer");
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.gray;
        var light = new GameObject("Key").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(30, -30, 0);
        Capture(camera, "replay-check");
        var recorder = camera.gameObject.AddComponent<KillcamRecorder>();
        typeof(DeadCamera).GetField("_recorder", flags).SetValue(replay, recorder);
        var view = typeof(KillcamRecorder).GetProperty("FirstPerson", flags);
        view.SetValue(recorder, true);
        Step(-0.8f);
        if (Vector3.Distance(camera.transform.position, killer.head.position) > 0.01f) throw new Exception("Incorrect POV");
        Capture(camera, "replay-first");
        view.SetValue(recorder, false);
        Step(0);
        if (!rifle.particleSystem.isPlaying) throw new Exception("No fatal shot");
        var line = shooter.GetComponent<LineRenderer>();
        if (!line || !line.enabled || Vector3.Distance(line.GetPosition(0), rifle.tip.position) > 0.01f ||
            Vector3.Distance(line.GetPosition(1), body.transform.position) > 0.5f)
            throw new Exception("Fatal shot missed its endpoints");
        rifle.particleSystem.Simulate(0.02f);
        Capture(camera, "replay-shot");
        Step(0.85f);
        if (body.transform.position.y > -0.8f || line.enabled) throw new Exception("Incorrect death pose or lingering tracer");
        Capture(camera, "replay-fall");
        view.SetValue(recorder, true);
        typeof(DeadCamera).GetField("_camera", flags).SetValue(replay, camera);
        typeof(DeadCamera).GetField("_originalFov", flags).SetValue(replay, 75f);
        state.WeaponManager.CurrentWeapon = state.weapons[2];
        state.Aiming = true;
        frame = Activator.CreateInstance(frame.GetType(), killer, victim);
        Step(-0.4f);
        if (camera.fieldOfView != 30f) throw new Exception("Missing sniper zoom");
        Capture(camera, "replay-zoom");
        typeof(DeadCamera).GetField("_fatalWeapon", flags).SetValue(replay, 2);
        typeof(DeadCamera).GetField("_fatalAim", flags).SetValue(replay, false);
        Step(0f);
        if (camera.fieldOfView != 75f) throw new Exception("No-scope did not clear zoom");
        state.Aiming = false;
        killer.transform.position += Vector3.right;
        frame = Activator.CreateInstance(frame.GetType(), killer, victim);
        Step(1f);
        if (Vector3.Distance(camera.transform.position, killer.head.position) > 0.01f || camera.fieldOfView != 75f)
            throw new Exception("Missing post-shot movement");
        typeof(DeadCamera).GetField("_camera", flags).SetValue(replay, null);
        CheckModes(fixtures);
        Object.DestroyImmediate(shooter);
        Object.DestroyImmediate(body);
        Object.DestroyImmediate(fixtures);
        CheckSmoke();
        var sample = new Texture2D(480, 270, TextureFormat.RGB24, false);
        var feed = typeof(KillcamRecorder).GetField("_feed", flags).GetValue(recorder);
        var read = feed.GetType().GetMethod("ReadFrame", flags);
        var picture = feed.GetType().GetMethod("Picture");
        var small = sample.EncodeToJPG(65);
        sample.LoadImage(System.IO.File.ReadAllBytes("Logs/replay-check.png"));
        var large = sample.EncodeToJPG(65);
        read.Invoke(feed, new object[] { 30, large });
        if (picture.Invoke(feed, new object[] { 0f }) != null) throw new Exception("Incorrect JPEG size accepted");
        read.Invoke(feed, new object[] { 30, small });
        if (picture.Invoke(feed, new object[] { 0f }) == null) throw new Exception("No POV picture");
        sample.LoadImage(System.IO.File.ReadAllBytes("Logs/replay-first.png"));
        KillcamVideo.Save($"Logs/test-{Guid.NewGuid():N}.avi", new[] { large, sample.EncodeToJPG(65) }, 800, 450, 20);
        Object.DestroyImmediate(sample);
        ((IDisposable)feed).Dispose();
        CheckMapsAndAudio();
    }

    private static void CheckModes(GameObject fixtures)
    {
        var player = fixtures.AddComponent<Multiplayer.Entity.Server.ServerPlayer>();
        var type = player.GetType();
        var award = type.GetMethod("AwardJuggernautHealth", BindingFlags.NonPublic | BindingFlags.Static);
        player.Health = 70;
        for (int i = 0; i < 6; i++) award.Invoke(null, new object[] { player });
        if (player.Health != 220 || player.MaxHealth != 250) throw new Exception("Juggernaut bonus did not stack");
        player.Dead = true;
        award.Invoke(null, new object[] { player });
        if (player.Health != 220) throw new Exception("Dead attacker earned health");
        player.CurrentWeaponIndex = 3;
        for (int i = 0; i < 4; i++) player.Weapons[i] = 2;
        type.GetMethod("EquipKnifeOnly", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(player, null);
        if (player.CurrentWeaponIndex != 0 || !player.Weapons.SequenceEqual(new short[] { 3, -1, -1, -1 }))
            throw new Exception("Knife loadout retained a gun");
        var table = AssetDatabase.LoadAssetAtPath<UnityEngine.Localization.Tables.StringTable>("Assets/Localization/UI Text_en.asset");
        foreach (var mode in new[] { Multiplayer.GameMode.Juggernaut, Multiplayer.GameMode.KnifeFlight })
        {
            if (!GameModes.Create(mode, fixtures) || table.GetEntry(mode.ToString()) == null ||
                table.GetEntry(mode + "_Map") == null || table.GetEntry("gm_" + mode.ToString().ToLowerInvariant() + "_desc") == null)
                throw new Exception("Missing game mode or label " + mode);
        }
        Debug.Log("Mode checks passed, including loadout, bonus health and voting labels");
    }

    private static void CheckMapsAndAudio()
    {
        var init = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Init/SteamManager.prefab");
        var audio = init.GetComponentInChildren<Audio.AudioManager>(true);
        var all = audio.sounds.Concat(audio.footsteps).Concat(audio.jumps).ToArray();
        Debug.Log($"Sound checks: {all.Count(s => s.clip)}/{all.Length}");
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/LoadScene.unity");
        var guns = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Firearms>(true)).ToList();
        Debug.Log($"Gun checks: {guns.Count} weapons, missing {string.Join(", ", guns.Where(g => !g.shoot).Select(g => g.name))}");
        if (all.Any(s => !s.clip) || guns.Count == 0 || guns.Any(g => !g.shoot)) throw new Exception("Missing audio");
        foreach (var map in new[] { "Water", "Pool Banana", "ShootingRange" })
        {
            var level = EditorSceneManager.OpenScene($"Assets/Scenes/{map}.unity");
            var water = level.GetRootGameObjects().First(g => g.name.StartsWith("WaterBlock"));
            var surface = water.GetComponent<MeshRenderer>();
            Debug.Log($"Map checks: {map} sky {RenderSettings.skybox?.shader.name}, surface {surface.sharedMaterial?.shader.name}, extent {surface.bounds.size}");
            if (!RenderSettings.skybox || !RenderSettings.skybox.shader.name.StartsWith("Skybox/") ||
                surface.bounds.size.x < 1 || !surface.sharedMaterial || ShaderUtil.ShaderHasError(surface.sharedMaterial.shader))
                throw new Exception("Missing sky or water");
            var cam = new GameObject("Pool preview").AddComponent<Camera>();
            cam.transform.position = surface.bounds.center + new Vector3(0, 2, -4);
            cam.transform.rotation = Quaternion.Euler(10, 0, 0);
            cam.clearFlags = CameraClearFlags.Skybox;
            Capture(cam, "pool-" + map);
        }
    }

    private static void Capture(Camera camera, string name)
    {
        var rt = RenderTexture.GetTemporary(800, 450, 24);
        camera.targetTexture = rt;
        camera.Render();
        RenderTexture.active = rt;
        var shot = new Texture2D(800, 450, TextureFormat.RGB24, false);
        shot.ReadPixels(new Rect(0, 0, 800, 450), 0, 0);
        shot.Apply();
        System.IO.Directory.CreateDirectory("Logs");
        System.IO.File.WriteAllBytes("Logs/" + name + ".png", shot.EncodeToPNG());
        var pixels = shot.GetPixels32();
        if (pixels.All(pixel => pixel.Equals(pixels[0]))) throw new Exception("Empty replay render");
        RenderTexture.active = null;
        camera.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        Object.DestroyImmediate(shot);
    }

    private static void CheckSmoke()
    {
        var smoke = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/SmokeParticle.prefab")).GetComponent<ParticleSystem>();
        var main = smoke.main;
        var renderer = smoke.GetComponent<ParticleSystemRenderer>();
        smoke.Simulate(0.12f, true, true, false);
        Debug.Log($"Smoke checks: size {main.startSize.constant}, lifetime {main.startLifetime.constant}, alpha {main.startColor.color.a}, cap {renderer.maxParticleSize}, count {smoke.particleCount}, space {main.simulationSpace}");
        if (main.simulationSpace != ParticleSystemSimulationSpace.World || smoke.particleCount == 0 ||
            main.startSize.constant > 0.1f || main.startColor.color.a > 0.2f || renderer.maxParticleSize > 0.03f || main.maxParticles > 2)
            throw new Exception("Smoke is too large");
        smoke.Simulate(0.3f, true, true, false);
        if (smoke.particleCount != 0) throw new Exception("Smoke lingers");
        Object.DestroyImmediate(smoke.gameObject);
        Debug.Log("Visual checks passed");
    }
}
