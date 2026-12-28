using System.Collections.Generic;
using UnityEngine;

namespace Relicfall.Networking
{
    public enum SpectatorCameraMode { FollowBoss, FollowPlayer, FreeOrbit }

    /// <summary>
    /// 100ms Delayed Entity Snapshot Interpolator + Read-Only Spectator Mode Controller.
    /// Smoothly interpolates remote Drifters and the Colossus Boss between 20Hz authoritative snapshots
    /// and enables full Spectator camera switching with zero input authority.
    /// </summary>
    public sealed class SnapshotInterpolator : MonoBehaviour
    {
        [Header("Interpolation Tuning")]
        [SerializeField] private RelicfallWebSocketClient netClient;
        [SerializeField] private double interpolationDelayMs = 100.0;
        [SerializeField] private Transform bossTransform;
        [SerializeField] private Transform spectatorCamera;

        [Header("Spectator Mode Controls")]
        public SpectatorCameraMode spectatorMode = SpectatorCameraMode.FollowBoss;
        public float freeOrbitDistance = 16f;
        public float freeOrbitHeight = 11f;
        public float freeOrbitSpeed = 14f;

        private readonly List<NetSnapshotPacket> _snapshotBuffer = new();
        private readonly Dictionary<string, Transform> _remoteProxies = new();
        private int _followPlayerIdx;
        private float _orbitAngleDeg;

        public int LiveSpectatorCount { get; private set; }

        private void OnEnable()
        {
            if (netClient != null) netClient.OnSnapshot += PushSnapshot;
        }

        private void OnDisable()
        {
            if (netClient != null) netClient.OnSnapshot -= PushSnapshot;
        }

        public void RegisterRemoteProxy(string playerId, Transform proxyTransform)
        {
            _remoteProxies[playerId] = proxyTransform;
        }

        public void CycleSpectatorMode()
        {
            spectatorMode = (SpectatorCameraMode)(((int)spectatorMode + 1) % 3);
        }

        public void CycleSpectatedPlayer()
        {
            _followPlayerIdx++;
            spectatorMode = SpectatorCameraMode.FollowPlayer;
        }

        private void PushSnapshot(NetSnapshotPacket snap)
        {
            LiveSpectatorCount = snap.spectatorCount;
            _snapshotBuffer.Add(snap);
            if (_snapshotBuffer.Count > 30) _snapshotBuffer.RemoveAt(0);
        }

        private void Update()
        {
            if (netClient == null || !netClient.IsConnected || _snapshotBuffer.Count < 2) return;

            long renderTime = netClient.ClockSync.GetRenderServerTimeMs(interpolationDelayMs);

            // Locate bracketing snapshots [older, newer] around renderTime
            NetSnapshotPacket older = _snapshotBuffer[0];
            NetSnapshotPacket newer = _snapshotBuffer[_snapshotBuffer.Count - 1];

            for (int i = _snapshotBuffer.Count - 1; i > 0; i--)
            {
                if (_snapshotBuffer[i - 1].serverTimeMs <= renderTime && _snapshotBuffer[i].serverTimeMs >= renderTime)
                {
                    older = _snapshotBuffer[i - 1];
                    newer = _snapshotBuffer[i];
                    break;
                }
            }

            float span = Mathf.Max(1f, newer.serverTimeMs - older.serverTimeMs);
            float t = Mathf.Clamp01((renderTime - older.serverTimeMs) / span);

            // 1. Interpolate Colossus Boss
            if (bossTransform != null && older.boss != null && newer.boss != null)
            {
                bossTransform.position = Vector3.Lerp(older.boss.pos.ToUnity(), newer.boss.pos.ToUnity(), t);
                bossTransform.rotation = Quaternion.Slerp(
                    Quaternion.Euler(0f, older.boss.yaw * Mathf.Rad2Deg, 0f),
                    Quaternion.Euler(0f, newer.boss.yaw * Mathf.Rad2Deg, 0f),
                    t
                );
            }

            // 2. Interpolate Remote Drifters (excluding self if player)
            if (newer.players != null && older.players != null)
            {
                foreach (var np in newer.players)
                {
                    if (netClient.ActiveRole == "player" && np.id == netClient.LocalClientId) continue;
                    if (!_remoteProxies.TryGetValue(np.id, out var tr) || tr == null) continue;

                    NetPlayerSnapshot op = null;
                    foreach (var cand in older.players) { if (cand.id == np.id) { op = cand; break; } }

                    Vector3 startPos = op != null ? op.pos.ToUnity() : np.pos.ToUnity();
                    tr.position = Vector3.Lerp(startPos, np.pos.ToUnity(), t);
                    float startYaw = op != null ? op.yaw : np.yaw;
                    tr.rotation = Quaternion.Slerp(
                        Quaternion.Euler(0f, startYaw * Mathf.Rad2Deg, 0f),
                        Quaternion.Euler(0f, np.yaw * Mathf.Rad2Deg, 0f),
                        t
                    );
                }
            }

            // 3. Drive Spectator Mode Camera if observing
            if (netClient.ActiveRole == "spectator" && spectatorCamera != null)
            {
                UpdateSpectatorCamera(newer);
            }
        }

        private void UpdateSpectatorCamera(NetSnapshotPacket latest)
        {
            Vector3 focus = Vector3.zero;
            if (spectatorMode == SpectatorCameraMode.FollowBoss && bossTransform != null)
            {
                focus = bossTransform.position;
            }
            else if (spectatorMode == SpectatorCameraMode.FollowPlayer && latest.players != null && latest.players.Length > 0)
            {
                var target = latest.players[_followPlayerIdx % latest.players.Length];
                focus = target.pos.ToUnity();
            }

            _orbitAngleDeg += (spectatorMode == SpectatorCameraMode.FreeOrbit ? freeOrbitSpeed : 4f) * Time.deltaTime;
            float rad = _orbitAngleDeg * Mathf.Deg2Rad;
            Vector3 camOffset = new(Mathf.Sin(rad) * freeOrbitDistance, freeOrbitHeight, Mathf.Cos(rad) * freeOrbitDistance);
            spectatorCamera.position = Vector3.Lerp(spectatorCamera.position, focus + camOffset, Time.deltaTime * 5f);
            spectatorCamera.LookAt(focus + Vector3.up * 1.6f);
        }
    }
}
