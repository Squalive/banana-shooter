using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Menu;
using Multiplayer.Entity.Client;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlayerCameraController
{
    public sealed class KillcamRecorder : MonoBehaviour
    {
        private const int Width = 960, Height = 540, Rate = 20;
        private const string Preference = "Killcam.FirstPerson";
        private readonly KillcamFeed _feed = new KillcamFeed();
        private readonly List<byte[]> _frames = new();
        private bool _active, _save, _sharing;
        private double _start, _next, _confirmUntil, _noticeUntil;
        private string _notice;
        private RenderTexture _screen;
        private Texture2D _small, _large;
        private Texture _picture;
        internal bool FirstPerson { get; private set; }
        private static bool Paused => GameUIManager.Instance && GameUIManager.Instance.pause;

        private void OnEnable()
        {
            FirstPerson = PlayerPrefs.GetInt(Preference, 0) == 1;
            StartCoroutine(Record());
        }

        internal void Begin(ulong killer)
        {
            _frames.Clear();
            _active = true;
            _start = Time.unscaledTimeAsDouble;
            _feed.StopSharing();
            _feed.Begin(killer);
        }

        internal void End()
        {
            _active = false;
            _picture = null;
            _feed.End();
            if (_save) Save();
        }

        internal void OnKill(ulong victim)
        {
            if (_sharing) _feed.OfferKill(victim);
        }

        internal void Playback(float sinceHit)
        {
            _picture = FirstPerson ? _feed.Picture(sinceHit) : null;
        }

        private void Notice(string message, float seconds = 3)
        {
            _notice = message;
            _noticeUntil = Time.unscaledTimeAsDouble + seconds;
        }

        private void Update()
        {
            _feed.Tick(FirstPerson, _sharing);
            var keys = Keyboard.current;
            if (keys == null || (Chat.Instance && Chat.Instance.IsChat())) return;
            if (keys.f7Key.wasPressedThisFrame)
            {
                FirstPerson = !FirstPerson;
                PlayerPrefs.SetInt(Preference, FirstPerson ? 1 : 0);
                PlayerPrefs.Save();
                Notice(FirstPerson ? "First-person killcam" : "Third-person killcam");
            }
            if (keys.f6Key.wasPressedThisFrame)
            {
                if (_sharing || Time.unscaledTimeAsDouble < _confirmUntil)
                {
                    _sharing = !_sharing;
                    _confirmUntil = 0;
                    if (!_sharing) _feed.StopSharing();
                    Notice(_sharing ? "Sharing kill views with Steam friends this session" : "Kill view sharing off");
                }
                else
                {
                    _confirmUntil = Time.unscaledTimeAsDouble + 8;
                    Notice("F6 again to share 3.5s of game video with Steam friends you kill. Includes HUD and visible chat. They can save it.", 8);
                }
            }
            if (keys.f8Key.wasPressedThisFrame)
            {
                if (_active)
                {
                    _save = true;
                    Notice("Saving full clip at respawn");
                }
                else Save();
            }
        }

        private void Save()
        {
            _save = false;
            if (_frames.Count == 0) { Notice("No killcam recorded yet"); return; }
            try
            {
                string videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
                if (string.IsNullOrEmpty(videos)) videos = Application.persistentDataPath;
                string file = Path.Combine(videos, "BananaShooter2", "Killcam-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".avi");
                KillcamVideo.Save(file, _frames, Width, Height, Rate);
                Notice("Saved to " + file, 5);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                Notice("Could not save the killcam. Check available disk space.");
            }
        }

        private IEnumerator Record()
        {
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                if (!Application.isFocused || Paused || (Chat.Instance && Chat.Instance.IsChat())) continue;
                double now = Time.unscaledTimeAsDouble;
                if (_active)
                {
                    int index = Mathf.FloorToInt((float)(now - _start) * Rate);
                    if (index >= Rate * 5 || index < _frames.Count) continue;
                    var jpeg = Capture(ref _large, Width, Height, 82);
                    // Repeat dropped frames so the file plays at the same speed on slower systems.
                    while (_frames.Count < index) _frames.Add(_frames.Count > 0 ? _frames[_frames.Count - 1] : jpeg);
                    _frames.Add(jpeg);
                }
                else if (_sharing && now >= _next)
                {
                    var local = ClientPlayer.LocalPlayer;
                    if (!local || local.Dead || local.specting) continue;
                    _feed.Record(Capture(ref _small, KillcamFeed.Width, KillcamFeed.Height, 65), now);
                    _next = Math.Max(_next + 1.0 / KillcamFeed.Rate, now + 0.5 / KillcamFeed.Rate);
                }
            }
        }

        private byte[] Capture(ref Texture2D image, int width, int height, int quality)
        {
            if (!_screen || _screen.width != Screen.width || _screen.height != Screen.height)
            {
                if (_screen) Destroy(_screen);
                _screen = new RenderTexture(Screen.width, Screen.height, 0);
            }
            if (!image) image = new Texture2D(width, height, TextureFormat.RGB24, false);
            var old = RenderTexture.active;
            var scaled = RenderTexture.GetTemporary(width, height, 0);
            try
            {
                ScreenCapture.CaptureScreenshotIntoRenderTexture(_screen);
                Graphics.Blit(_screen, scaled);
                RenderTexture.active = scaled;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                return image.EncodeToJPG(quality);
            }
            finally
            {
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(scaled);
            }
        }

        internal bool DrawView()
        {
            if (!FirstPerson || !_picture || Paused) return false;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _picture, ScaleMode.StretchToFill);
            return true;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            int previous = GUI.depth;
            GUI.depth = -100;
            if (Paused || _active)
            {
                string view = !FirstPerson ? "Third person" : _picture ? "Killer footage" : "First person (reconstructed)";
                string controls = $"F7  {view}     F8  Save clip     F6  Share POV: {(_sharing ? "On" : "Off")}";
                GUI.Box(new Rect(Screen.width / 2f - 240, 65, 480, 28), controls);
            }
            if (Time.unscaledTimeAsDouble < _noticeUntil)
            {
                float width = Mathf.Min(850, Screen.width - 16);
                GUI.Box(new Rect((Screen.width - width) / 2, 98, width, 35), _notice);
            }
            GUI.depth = previous;
        }

        private void OnDisable()
        {
            _sharing = false;
            _confirmUntil = 0;
            StopAllCoroutines();
            End();
            _feed.StopSharing();
            if (_screen) Destroy(_screen);
            if (_large) Destroy(_large);
            if (_small) Destroy(_small);
        }

        private void OnDestroy() => _feed.Dispose();
    }
}
