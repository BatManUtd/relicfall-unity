using System;
using UnityEngine;

namespace Relicfall.Networking
{
    [Serializable]
    public struct NetVec3
    {
        public float x;
        public float y;
        public float z;

        public Vector3 ToUnity() => new(x, y, z);
        public static NetVec3 FromUnity(Vector3 v) => new() { x = v.x, y = v.y, z = v.z };
    }

    [Serializable]
    public class NetEnvelope
    {
        public string type;
    }

    [Serializable]
    public class NetJoinPacket
    {
        public string type = "JOIN";
        public string name;
        public string heroClass;
        public string role; // "player" or "spectator"
        public string roomId;
    }

    [Serializable]
    public class NetPingPacket
    {
        public string type = "PING";
        public long clientSendMs;
    }

    [Serializable]
    public class NetInputPacket
    {
        public string type = "INPUT";
        public int seq;
        public float dt;
        public long clientTimeMs;
        public long renderServerTimeMs;
        public float moveX;
        public float moveZ;
        public float aimYaw;
        public bool attack;
        public bool dodge;
        public int skillSlot;
        public bool ultimate;
    }

    [Serializable]
    public class NetWelcomePacket
    {
        public string type;
        public string clientId;
        public string role;
        public string roomId;
        public int tickRate;
        public int snapshotRate;
        public long serverTimeMs;
        public int serverTick;
    }

    [Serializable]
    public class NetPongPacket
    {
        public string type;
        public long clientSendMs;
        public long serverRecvMs;
        public long serverSendMs;
        public int serverTick;
    }

    [Serializable]
    public class NetPlayerSnapshot
    {
        public string id;
        public string name;
        public string heroClass;
        public NetVec3 pos;
        public NetVec3 vel;
        public float yaw;
        public int hp;
        public int maxHp;
        public int ultCharge;
        public int combo;
        public bool dodging;
        public int lastProcessedSeq;
        public float[] skillCooldowns;
    }

    [Serializable]
    public class NetTelegraphSnapshot
    {
        public int id;
        public float x;
        public float z;
        public float radius;
        public float progress;
    }

    [Serializable]
    public class NetBossSnapshot
    {
        public string id;
        public string name;
        public NetVec3 pos;
        public float yaw;
        public int hp;
        public int maxHp;
        public int phase;
        public int staggerPct;
        public NetTelegraphSnapshot[] telegraphs;
    }

    [Serializable]
    public class NetCombatEvent
    {
        public string kind;
        public string sourceId;
        public string targetId;
        public int value;
        public NetVec3 pos;
    }

    [Serializable]
    public class NetSnapshotPacket
    {
        public string type;
        public int tick;
        public long serverTimeMs;
        public int spectatorCount;
        public NetPlayerSnapshot[] players;
        public NetBossSnapshot boss;
        public NetCombatEvent[] events;
    }
}
