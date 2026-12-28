using System;
using System.Collections.Generic;
using UnityEngine;

namespace Relicfall.Networking
{
    /// <summary>
    /// NTP-style Sliding-Window Clock Synchronization Estimator.
    /// Computes accurate round-trip latency (RTT) and client-to-server clock offset
    /// while rejecting jitter spikes, enabling precise interpolation and lag compensation.
    /// </summary>
    public sealed class ClockSyncEstimator
    {
        private struct Sample
        {
            public double rttMs;
            public double offsetMs;
        }

        private readonly List<Sample> _window = new();
        private readonly int _maxSamples;

        public double SmoothedRttMs { get; private set; }
        public double ClockOffsetMs { get; private set; }
        public bool IsSynchronized => _window.Count > 0;

        public ClockSyncEstimator(int windowSize = 10)
        {
            _maxSamples = Mathf.Max(3, windowSize);
        }

        public static long GetLocalMonotonicMs()
        {
            return (long)(Time.realtimeSinceStartupAsDouble * 1000.0);
        }

        public void RecordPong(long clientSendMs, long serverRecvMs, long serverSendMs, long clientRecvMs)
        {
            // NTP equations:
            // RTT = (T4 - T1) - (T3 - T2)
            // Offset = ((T2 - T1) + (T3 - T4)) / 2
            double rtt = Math.Max(0.0, (clientRecvMs - clientSendMs) - (serverSendMs - serverRecvMs));
            double offset = ((serverRecvMs - clientSendMs) + (serverSendMs - clientRecvMs)) * 0.5;

            _window.Add(new Sample { rttMs = rtt, offsetMs = offset });
            if (_window.Count > _maxSamples) _window.RemoveAt(0);

            // Sort by RTT and average the lowest-jitter 60% samples (rejects mobile LTE spikes)
            var sorted = new List<Sample>(_window);
            sorted.Sort((a, b) => a.rttMs.CompareTo(b.rttMs));
            int keep = Math.Max(1, (int)Math.Ceiling(sorted.Count * 0.6));

            double rttSum = 0.0;
            double offSum = 0.0;
            for (int i = 0; i < keep; i++)
            {
                rttSum += sorted[i].rttMs;
                offSum += sorted[i].offsetMs;
            }

            SmoothedRttMs = rttSum / keep;
            ClockOffsetMs = offSum / keep;
        }

        public long EstimatedServerTimeMs => (long)Math.Round(GetLocalMonotonicMs() + ClockOffsetMs);

        /// <summary>
        /// Exact interpolated server timestamp currently rendered for remote entities & boss,
        /// sent inside attack packets so the server can rewind hitboxes accurately.
        /// </summary>
        public long GetRenderServerTimeMs(double interpolationDelayMs = 100.0)
        {
            return (long)Math.Round(EstimatedServerTimeMs - interpolationDelayMs);
        }
    }
}
