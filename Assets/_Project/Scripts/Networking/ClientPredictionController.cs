using System.Collections.Generic;
using UnityEngine;

namespace Relicfall.Networking
{
    /// <summary>
    /// Client-Side Prediction & Authoritative Server Reconciliation Controller.
    /// Applies player movement immediately at 0ms local latency, tags each tick with a monotonic seq,
    /// buffers unacknowledged inputs, and smoothly reconciles against authoritative server snapshots.
    /// </summary>
    public sealed class ClientPredictionController : MonoBehaviour
    {
        private struct PendingInput
        {
            public NetInputPacket packet;
            public Vector3 predictedPosition;
        }

        [SerializeField] private RelicfallWebSocketClient netClient;
        [SerializeField] private Transform localHeroTransform;
        [SerializeField] private float moveSpeed = 9.8f;
        [SerializeField] private float arenaRadius = 21f;
        [SerializeField] private float reconciliationSnapThreshold = 2.5f;
        [SerializeField] private float reconciliationSmoothRate = 18f;

        private readonly List<PendingInput> _pendingInputs = new();
        private int _inputSeq;
        private Vector3 _predictedPos;
        private Vector3 _visualErrorOffset;

        private void OnEnable()
        {
            if (netClient != null) netClient.OnSnapshot += ReconcileSnapshot;
        }

        private void OnDisable()
        {
            if (netClient != null) netClient.OnSnapshot -= ReconcileSnapshot;
        }

        public void SubmitLocalTick(Vector2 move, float aimYaw, bool attack, bool dodge, int skillSlot, bool ultimate, float dt)
        {
            if (netClient == null || !netClient.IsConnected || netClient.ActiveRole != "player") return;

            _inputSeq += 1;
            var pkt = new NetInputPacket
            {
                seq = _inputSeq,
                dt = dt,
                clientTimeMs = ClockSyncEstimator.GetLocalMonotonicMs(),
                renderServerTimeMs = netClient.ClockSync.GetRenderServerTimeMs(100.0),
                moveX = Mathf.Clamp(move.x, -1f, 1f),
                moveZ = Mathf.Clamp(move.y, -1f, 1f),
                aimYaw = aimYaw,
                attack = attack,
                dodge = dodge,
                skillSlot = skillSlot,
                ultimate = ultimate
            };

            // Predict locally immediately (0ms perceived latency)
            _predictedPos = SimulateStep(_predictedPos, pkt);
            _pendingInputs.Add(new PendingInput { packet = pkt, predictedPosition = _predictedPos });
            if (_pendingInputs.Count > 120) _pendingInputs.RemoveAt(0);

            netClient.SendInput(pkt);
        }

        private Vector3 SimulateStep(Vector3 startPos, NetInputPacket pkt)
        {
            Vector2 mv = new(pkt.moveX, pkt.moveZ);
            if (mv.sqrMagnitude > 1f) mv.Normalize();
            float speedMult = pkt.dodge ? 2.3f : 1f;

            Vector3 next = startPos + new Vector3(mv.x, 0f, mv.y) * (moveSpeed * speedMult * pkt.dt);
            float dist = new Vector2(next.x, next.z).magnitude;
            if (dist > arenaRadius)
            {
                next.x = (next.x / dist) * arenaRadius;
                next.z = (next.z / dist) * arenaRadius;
            }
            return next;
        }

        private void ReconcileSnapshot(NetSnapshotPacket snap)
        {
            if (snap.players == null || string.IsNullOrEmpty(netClient.LocalClientId)) return;

            NetPlayerSnapshot self = null;
            foreach (var p in snap.players)
            {
                if (p.id == netClient.LocalClientId) { self = p; break; }
            }
            if (self == null) return;

            // Drop all inputs already confirmed by the authoritative server
            _pendingInputs.RemoveAll(item => item.packet.seq <= self.lastProcessedSeq);

            // Re-simulate remaining unacknowledged inputs on top of server's authoritative state
            Vector3 serverCorrected = self.pos.ToUnity();
            for (int i = 0; i < _pendingInputs.Count; i++)
            {
                serverCorrected = SimulateStep(serverCorrected, _pendingInputs[i].packet);
            }

            Vector3 delta = _predictedPos - serverCorrected;
            _predictedPos = serverCorrected;

            if (delta.magnitude > reconciliationSnapThreshold)
            {
                _visualErrorOffset = Vector3.zero;
            }
            else if (delta.magnitude > 0.02f)
            {
                // Decay small prediction discrepancy smoothly instead of harsh rubberbanding
                _visualErrorOffset += delta;
            }
        }

        private void LateUpdate()
        {
            if (localHeroTransform == null || netClient == null || !netClient.IsConnected || netClient.ActiveRole != "player") return;
            _visualErrorOffset = Vector3.Lerp(_visualErrorOffset, Vector3.zero, 1f - Mathf.Exp(-Time.deltaTime * reconciliationSmoothRate));
            localHeroTransform.position = _predictedPos + _visualErrorOffset;
        }
    }
}
