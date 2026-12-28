using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using Steamworks.NET;
using UnityEngine;

namespace PlayerCameraController
{
    // Optional, separate Steam channel. No changes to Riptide packets or dedicated servers.
    // Both sides must see the corresponding kill. Requests cannot select arbitrary times.
    internal sealed class KillcamFeed : IDisposable
    {
        public const int Width = 480, Height = 270, Rate = 12;
        private const int Channel = 29471, Magic = 0x314D434B, Header = 12;
        private const int Before = 30, After = Rate, Count = Before + After + 1;
        private readonly Queue<(double time, byte[] jpeg)> _history = new();
        private readonly Dictionary<ulong, Offer> _offers = new();
        private readonly List<ulong> _expired = new();
        private readonly IntPtr[] _incoming = new IntPtr[6];
        private readonly byte[][] _frames = new byte[Count][];
        private Callback<SteamNetworkingMessagesSessionRequest_t> _callback;
        private ulong _killer;
        private int _request, _displayed = -1;
        private double _retry;
        private Texture2D _picture;
        private byte[] _jpegHeader;

        private sealed class Offer
        {
            public double Time;
            public int Request;
            public int Next;
            public readonly byte[][] Frames = new byte[Count][];
        }

        private static bool Friend(ulong id) => id != 0 && SteamManager.Initialized &&
            SteamFriends.HasFriend(new CSteamID(id), EFriendFlags.k_EFriendFlagImmediate);

        public void Record(byte[] jpeg, double now)
        {
            if (jpeg.Length > 64000) return;
            _history.Enqueue((now, jpeg));
            while (_history.Count > Count || now - _history.Peek().time > 2.6) _history.Dequeue();
            foreach (var offer in _offers.Values)
            {
                int i = Before + Mathf.RoundToInt((float)(now - offer.Time) * Rate);
                if (i >= Before && i < Count) offer.Frames[i] = jpeg;
            }
        }

        public void OfferKill(ulong victim)
        {
            if (!Friend(victim) || _history.Count == 0 || _offers.Count >= 4) return;
            var offer = new Offer { Time = Time.unscaledTimeAsDouble };
            foreach (var sample in _history)
            {
                int i = Before - Mathf.RoundToInt((float)(offer.Time - sample.time) * Rate);
                if (i >= 0 && i <= Before) offer.Frames[i] = sample.jpeg;
            }
            _offers[victim] = offer;
        }

        public void StopSharing()
        {
            _history.Clear();
            _offers.Clear();
        }

        public void Begin(ulong killer)
        {
            End();
            if (!Friend(killer)) return;
            _killer = killer;
            _request = Guid.NewGuid().GetHashCode() | 1;
            _retry = 0;
        }

        public void End()
        {
            _killer = 0;
            _displayed = -1;
            Array.Clear(_frames, 0, Count);
        }

        private static void Send(ulong id, int request, int index, byte[] data)
        {
            var peer = new SteamNetworkingIdentity();
            peer.SetSteamID64(id);
            int size = Header + (data?.Length ?? 0);
            var ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.WriteInt32(ptr, Magic);
                Marshal.WriteInt32(ptr, 4, request);
                Marshal.WriteInt32(ptr, 8, index);
                if (data != null) Marshal.Copy(data, 0, IntPtr.Add(ptr, Header), data.Length);
                SteamNetworkingMessages.SendMessageToUser(ref peer, ptr, (uint)size,
                    Constants.k_nSteamNetworkingSend_Reliable, Channel);
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }

        private void Accept(SteamNetworkingMessagesSessionRequest_t session)
        {
            var id = session.m_identityRemote.GetSteamID64();
            if ((_offers.ContainsKey(id) || id == _killer) && Friend(id))
                SteamNetworkingMessages.AcceptSessionWithUser(ref session.m_identityRemote);
        }

        public void Tick(bool firstPerson, bool sharing)
        {
            if (!sharing && _offers.Count == 0 && _killer == 0) return;
            if (!SteamManager.Initialized) return;
            _callback ??= Callback<SteamNetworkingMessagesSessionRequest_t>.Create(Accept);
            double now = Time.unscaledTimeAsDouble;
            if (firstPerson && _killer != 0 && _displayed < 0 && now >= _retry)
            {
                Send(_killer, _request, -1, null);
                _retry = now + 0.5;
            }
            int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, _incoming, _incoming.Length);
            for (int i = 0; i < count; i++)
            {
                try { Receive(Marshal.PtrToStructure<SteamNetworkingMessage_t>(_incoming[i])); }
                finally { SteamNetworkingMessage_t.Release(_incoming[i]); }
            }
            _expired.Clear();
            foreach (var entry in _offers)
            {
                var offer = entry.Value;
                double age = now - offer.Time;
                if (age > 4 || offer.Next == Count) { _expired.Add(entry.Key); continue; }
                if (offer.Request == 0) continue;
                // Pace the stream and leave time for the last few post-hit frames to arrive.
                int ready = Math.Min(Count, Before + (int)(age * Rate));
                for (int n = 0; n < 2 && offer.Next < ready; n++)
                {
                    int i = offer.Next++;
                    if (offer.Frames[i] != null) Send(entry.Key, offer.Request, i, offer.Frames[i]);
                }
            }
            foreach (var id in _expired) _offers.Remove(id);
        }

        private void Receive(SteamNetworkingMessage_t message)
        {
            if (message.m_cbSize < Header || message.m_cbSize > 64000 + Header ||
                Marshal.ReadInt32(message.m_pData) != Magic) return;
            ulong peer = message.m_identityPeer.GetSteamID64();
            int request = Marshal.ReadInt32(message.m_pData, 4);
            int index = Marshal.ReadInt32(message.m_pData, 8);
            if (index == -1 && message.m_cbSize == Header && _offers.TryGetValue(peer, out var offer))
            {
                if (offer.Request == 0 && Friend(peer)) offer.Request = request;
                return;
            }
            if (peer != _killer || peer == 0 || request != _request || index < 0 || index >= Count ||
                _frames[index] != null) return;
            var bytes = new byte[message.m_cbSize - Header];
            Marshal.Copy(IntPtr.Add(message.m_pData, Header), bytes, 0, bytes.Length);
            ReadFrame(index, bytes);
        }

        private void ReadFrame(int index, byte[] bytes)
        {
            // Only accept the same fixed-size, single-scan JPEG format emitted by this build.
            if (_jpegHeader == null)
            {
                var sample = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                var jpeg = sample.EncodeToJPG(65);
                if (Application.isPlaying) UnityEngine.Object.Destroy(sample);
                else UnityEngine.Object.DestroyImmediate(sample);
                int pos = 2;
                while (pos + 4 < jpeg.Length && jpeg[pos] == 255)
                {
                    bool scan = jpeg[pos + 1] == 218;
                    pos += 2 + (jpeg[pos + 2] << 8) + jpeg[pos + 3];
                    if (!scan) continue;
                    _jpegHeader = new byte[pos];
                    Array.Copy(jpeg, _jpegHeader, pos);
                    break;
                }
            }
            if (_jpegHeader == null || bytes.Length < _jpegHeader.Length + 2 ||
                bytes[bytes.Length - 2] != 255 || bytes[bytes.Length - 1] != 217) return;
            for (int j = 0; j < _jpegHeader.Length; j++) if (bytes[j] != _jpegHeader[j]) return;
            for (int j = _jpegHeader.Length; j < bytes.Length - 2; j++)
                if (bytes[j] == 255 && bytes[j + 1] != 0) return;
            _frames[index] = bytes;
        }

        public Texture Picture(float sinceHit)
        {
            int frame = Mathf.Clamp(Before + Mathf.RoundToInt(sinceHit * Rate), 0, Count - 1);
            for (int i = frame; i >= Mathf.Max(frame - 3, 0); i--)
            {
                if (_frames[i] == null || (frame >= Before && i < Before)) continue;
                if (_displayed == i) return _picture;
                if (!_picture) _picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                if (!_picture.LoadImage(_frames[i])) return null;
                _displayed = i;
                return _picture;
            }
            return null;
        }

        public void Dispose()
        {
            _callback?.Dispose();
            if (!_picture) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(_picture);
            else UnityEngine.Object.DestroyImmediate(_picture);
        }
    }
}
