using System.Collections.Generic;
using Multiplayer;
using Riptide;
using UnityEngine;
using UnityEngine.Scripting;

namespace Evade
{
    public enum EvadeSyncOpcode : byte
    {
        ChaserSpawn = 1,
        ChaserPositions = 2,
        ChaserDespawn = 3,
        RoundMeta = 4,
        PlayerState = 5,
        KnockbackEffect = 6,
        PlayerRemoved = 7,
        ChaserSpawnSpot = 8,
    }

    public enum EvadeActionOpcode : byte
    {
        ToggleCarry = 1,
        SetReviveHold = 2,
        ShoveChaser = 3,
    }

    /// <summary>
    /// Outbound Riptide packet builders/senders for ServerToClientId.EvadeSync and
    /// ClientToServerId.EvadeAction. Inbound [MessageHandler] entry points live on
    /// EvadeMode (MonoBehaviour) with [Preserve] and link.xml protection so UnityLinker
    /// never strips them at Managed Stripping Level High.
    /// </summary>
    [Preserve]
    public static class EvadeNetworking
    {
        public static void SendChaserSpawnToAll(ushort chaserId, byte variantIndex, Vector3 position)
        {
            if (NetworkServerManager.Instance == null || NetworkServerManager.Instance.Server == null)
            {
                return;
            }

            Message msg = BuildChaserSpawnMessage(chaserId, variantIndex, position);
            NetworkServerManager.Instance.Server.SendToAll(msg);
        }

        public static void SendChaserSpawnToClient(ushort toClient, ushort chaserId, byte variantIndex, Vector3 position)
        {
            if (NetworkServerManager.Instance == null || NetworkServerManager.Instance.Server == null)
            {
                return;
            }

            Message msg = BuildChaserSpawnMessage(chaserId, variantIndex, position);
            NetworkServerManager.Instance.Server.Send(msg, toClient);
        }

        public static void SendChaserPositionsToAll(IReadOnlyList<EvadeChaserServer> chasers)
        {
            if (chasers == null || chasers.Count == 0)
            {
                return;
            }

            if (NetworkServerManager.Instance == null || NetworkServerManager.Instance.Server == null)
            {
                return;
            }

            int validTotal = 0;
            for (int i = 0; i < chasers.Count && validTotal < 255; i++)
            {
                if (chasers[i] != null)
                {
                    validTotal++;
                }
            }

            if (validTotal == 0)
            {
                return;
            }

            int maxPerPacket = EvadeChaserSyncMath.MaxChasersPerPositionPacket;
            int cursor = 0;
            int remaining = validTotal;
            while (remaining > 0)
            {
                int batchCount = remaining < maxPerPacket ? remaining : maxPerPacket;
                Message msg = Message.Create(MessageSendMode.Unreliable, (ushort)ServerToClientId.EvadeSync);
                msg.AddByte((byte)EvadeSyncOpcode.ChaserPositions);
                msg.AddByte((byte)batchCount);

                int written = 0;
                while (cursor < chasers.Count && written < batchCount)
                {
                    EvadeChaserServer chaser = chasers[cursor++];
                    if (chaser == null)
                    {
                        continue;
                    }

                    Vector3 vel = chaser.CurrentVelocity;
                    msg.AddUShort(chaser.ChaserId);
                    msg.AddVector3(chaser.transform.position);
                    msg.AddShort(EvadeChaserSyncMath.QuantizeVelocityComponent(vel.x));
                    msg.AddShort(EvadeChaserSyncMath.QuantizeVelocityComponent(vel.y));
                    msg.AddShort(EvadeChaserSyncMath.QuantizeVelocityComponent(vel.z));
                    msg.AddByte(EvadeChaserSyncMath.PackStateAndFlags(chaser.Brain.State, chaser.IsClimbing, chaser.IsDropping));
                    written++;
                }

                NetworkServerManager.Instance.Server.SendToAll(msg);
                remaining -= written;
                if (written == 0)
                {
                    break;
                }
            }
        }

        public static void SendChaserDespawnToAll(ushort chaserId)
        {
            if (NetworkServerManager.Instance == null || NetworkServerManager.Instance.Server == null)
            {
                return;
            }

            Message msg = Message.Create(MessageSendMode.Reliable, (ushort)ServerToClientId.EvadeSync);
            msg.AddByte((byte)EvadeSyncOpcode.ChaserDespawn);
            msg.AddUShort(chaserId);
            NetworkServerManager.Instance.Server.SendToAll(msg);
        }

        public static void SendRoundMetaToAll(int roundNumber, byte specialModifierId, byte standingCount, byte downedCount, byte totalParticipants, byte roundEndReason)
        {
            if (NetworkServerManager.Instance == null || NetworkServerManager.Instance.Server == null)
            {
                return;
            }

            Message msg = BuildRoundMetaMessage(roundNumber, specialModifierId, standingCount, downedCount, totalParticipants, roundEndReason);
            NetworkServerManager.Instance.Server.SendToAll(msg);
        }

        public static void SendRoundMetaToClient(ushort toClient, int roundNumber, byte specialModifierId, byte standingCount, byte downedCount, byte totalParticipants, byte roundEndReason)
        {
            if (NetworkServerManager.Instance == null || NetworkServerManager.Instance.Server == null)
            {
                return;
            }

            Message msg = BuildRoundMetaMessage(roundNumber, specialModifierId, standingCount, downedCount, totalParticipants, roundEndReason);
            NetworkServerManager.Instance.Server.Send(msg, toClient);
        }

        private static Message BuildRoundMetaMessage(int roundNumber, byte specialModifierId, byte standingCount, byte downedCount, byte totalParticipants, byte roundEndReason)
        {
            Message msg = Message.Create(MessageSendMode.Reliable, (ushort)ServerToClientId.EvadeSync);
            msg.AddByte((byte)EvadeSyncOpcode.RoundMeta);
            msg.AddInt(roundNumber);
            msg.AddByte(specialModifierId);
            msg.AddByte(standingCount);
            msg.AddByte(downedCount);
            msg.AddByte(totalParticipants);
            msg.AddByte(roundEndReason);
            return msg;
        }

        public static void SendPlayerRemovedToAll(ushort playerId)
        {
            if (NetworkServerManager.Instance == null || NetworkServerManager.Instance.Server == null)
            {
                return;
            }

            Message msg = Message.Create(MessageSendMode.Reliable, (ushort)ServerToClientId.EvadeSync);
            msg.AddByte((byte)EvadeSyncOpcode.PlayerRemoved);
            msg.AddUShort(playerId);
            NetworkServerManager.Instance.Server.SendToAll(msg);
        }

        public static void SendPlayerStateToAll(EvadePlayerDownState state)
        {
            if (state == null || NetworkServerManager.Instance == null || NetworkServerManager.Instance.Server == null)
            {
                return;
            }

            NetworkServerManager.Instance.Server.SendToAll(BuildPlayerStateMessage(state));
        }

        public static void SendPlayerStateToClient(ushort toClient, EvadePlayerDownState state)
        {
            if (state == null || NetworkServerManager.Instance == null || NetworkServerManager.Instance.Server == null)
            {
                return;
            }

            NetworkServerManager.Instance.Server.Send(BuildPlayerStateMessage(state), toClient);
        }

        private static Message BuildPlayerStateMessage(EvadePlayerDownState state)
        {
            Message msg = Message.Create(MessageSendMode.Reliable, (ushort)ServerToClientId.EvadeSync);
            msg.AddByte((byte)EvadeSyncOpcode.PlayerState);
            msg.AddUShort(state.PlayerId);
            msg.AddByte((byte)state.Status);
            msg.AddByte((byte)Mathf.Clamp(state.DownCount, 0, 255));
            msg.AddUShort(state.CarriedByPlayerId);
            msg.AddUShort(state.CarryingPlayerId);
            msg.AddFloat(state.ReviveProgress);
            msg.AddUShort(state.RevivingTargetId);
            return msg;
        }

        public static void SendToggleCarryToServer()
        {
            if (NetworkManager.Instance == null || NetworkManager.Instance.Client == null || !NetworkManager.Instance.Client.IsConnected)
            {
                return;
            }

            Message msg = Message.Create(MessageSendMode.Reliable, (ushort)ClientToServerId.EvadeAction);
            msg.AddByte((byte)EvadeActionOpcode.ToggleCarry);
            NetworkManager.Instance.Client.Send(msg);
        }

        public static void SendReviveHoldToServer(bool holding)
        {
            if (NetworkManager.Instance == null || NetworkManager.Instance.Client == null || !NetworkManager.Instance.Client.IsConnected)
            {
                return;
            }

            Message msg = Message.Create(MessageSendMode.Reliable, (ushort)ClientToServerId.EvadeAction);
            msg.AddByte((byte)EvadeActionOpcode.SetReviveHold);
            msg.AddBool(holding);
            NetworkManager.Instance.Client.Send(msg);
        }

        public static void SendShoveToServer(Vector3 aimForward)
        {
            if (NetworkManager.Instance == null || NetworkManager.Instance.Client == null || !NetworkManager.Instance.Client.IsConnected)
            {
                return;
            }

            Message msg = Message.Create(MessageSendMode.Reliable, (ushort)ClientToServerId.EvadeAction);
            msg.AddByte((byte)EvadeActionOpcode.ShoveChaser);
            msg.AddVector3(aimForward);
            NetworkManager.Instance.Client.Send(msg);
        }

        public static void SendKnockbackEffectToAll(ushort actorId, IReadOnlyList<EvadeShoveHit> hits)
        {
            if (NetworkServerManager.Instance == null || NetworkServerManager.Instance.Server == null)
            {
                return;
            }

            Message msg = Message.Create(MessageSendMode.Reliable, (ushort)ServerToClientId.EvadeSync);
            msg.AddByte((byte)EvadeSyncOpcode.KnockbackEffect);
            msg.AddUShort(actorId);
            byte count = (byte)(hits != null ? Mathf.Min(hits.Count, 255) : 0);
            msg.AddByte(count);
            for (int i = 0; i < count; i++)
            {
                msg.AddUShort(hits[i].ChaserId);
            }

            NetworkServerManager.Instance.Server.SendToAll(msg);
        }

        private static Message BuildChaserSpawnMessage(ushort chaserId, byte variantIndex, Vector3 position)
        {
            Message msg = Message.Create(MessageSendMode.Reliable, (ushort)ServerToClientId.EvadeSync);
            msg.AddByte((byte)EvadeSyncOpcode.ChaserSpawn);
            msg.AddUShort(chaserId);
            msg.AddByte(variantIndex);
            msg.AddVector3(position);
            return msg;
        }

        public static void SendChaserSpawnSpotToAll(Vector3 spawnSpot, uint releaseTick)
        {
            if (NetworkServerManager.Instance == null || NetworkServerManager.Instance.Server == null)
            {
                return;
            }

            NetworkServerManager.Instance.Server.SendToAll(BuildChaserSpawnSpotMessage(spawnSpot, releaseTick));
        }

        public static void SendChaserSpawnSpotToClient(ushort toClient, Vector3 spawnSpot, uint releaseTick)
        {
            if (NetworkServerManager.Instance == null || NetworkServerManager.Instance.Server == null)
            {
                return;
            }

            NetworkServerManager.Instance.Server.Send(BuildChaserSpawnSpotMessage(spawnSpot, releaseTick), toClient);
        }

        private static Message BuildChaserSpawnSpotMessage(Vector3 spawnSpot, uint releaseTick)
        {
            Message msg = Message.Create(MessageSendMode.Reliable, (ushort)ServerToClientId.EvadeSync);
            msg.AddByte((byte)EvadeSyncOpcode.ChaserSpawnSpot);
            msg.AddVector3(spawnSpot);
            msg.AddUInt(releaseTick);
            return msg;
        }
    }
}
