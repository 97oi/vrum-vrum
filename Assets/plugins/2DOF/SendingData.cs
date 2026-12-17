using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Threading;
using UnityEngine;

namespace _2DOF
{
    public sealed class SendingData
    {
        public const int WAIT_TIME = 20;
        private const double InputTimeout = 0.15;
        private const double ReturnDuration = 0.5;
        private const double MaxDegreesPerSecond = 6;
        private const string MAP_NAME = "2DOFMemoryDataGrabber";
        private readonly string _mapName;
        private readonly ObjectTelemetryData _data = new();
        private long _lastUpdate;
        private Thread _thread;
        private volatile bool _running;
        public volatile bool ChannelReady;
        public volatile string LastError;

        public SendingData() : this(MAP_NAME) { }

        internal SendingData(string mapName) { _mapName = mapName; }

        public void SetMotion(Vector3 angles, Vector3 velocity)
        {
            if (!IsFinite(angles) || !IsFinite(velocity))
            {
                ReturnToNeutral();
                return;
            }
            lock (_data)
            {
                _data.Angles = angles;
                _data.Velocity = velocity;
                _lastUpdate = Stopwatch.GetTimestamp();
            }
        }

        private static bool IsFinite(Vector3 value) =>
            float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);

        public void ReturnToNeutral()
        {
            lock (_data) _lastUpdate = 0;
        }

        public void SendingStart()
        {
            if (_thread != null && _thread.IsAlive) return;
            ReturnToNeutral();
            LastError = null;
            _running = true;
            _thread = new Thread(HandlerData) { IsBackground = true };
            _thread.Start();
        }

        public void SendingStop()
        {
            _running = false;
            _thread?.Join();
            _thread = null;
        }

        private void PreparePacket(double[] last, double[] packet, long now, double elapsed, ref double fade)
        {
            lock (_data)
            {
                if (_lastUpdate != 0 && (now - _lastUpdate) / (double)Stopwatch.Frequency <= InputTimeout)
                {
                    last[0] = _data.Angles.x;
                    last[1] = _data.Angles.y;
                    last[2] = _data.Angles.z;
                    last[3] = _data.Velocity.x;
                    last[4] = _data.Velocity.y;
                    last[5] = _data.Velocity.z;
                    fade = 1;
                }
                else fade = Math.Max(0, fade - elapsed / ReturnDuration);
            }
            double pitchStep = last[0] * fade - packet[0];
            double rollStep = last[2] * fade - packet[2];
            double distance = Math.Sqrt(pitchStep * pitchStep + rollStep * rollStep);
            double step = Math.Min(1, MaxDegreesPerSecond * Math.Min(elapsed, 0.04) / Math.Max(distance, 1e-9));
            packet[0] += pitchStep * step;
            packet[2] += rollStep * step;
            packet[1] = last[1] * fade;
            for (int i = 3; i < packet.Length; i++) packet[i] = last[i] * fade;
        }

        private void HandlerData()
        {
            try
            {
                // Только один экземпляр игры должен записывать телеметрию в общую память.
                using var writer = new Mutex(false, _mapName + ".FarshMatchWriter");
                try
                {
                    if (!writer.WaitOne(0)) throw new InvalidOperationException("Канал уже занят другой копией игры или Unity Play.");
                }
                catch (AbandonedMutexException) { } // Предыдущий процесс закрылся аварийно. Канал теперь наш.
                try { WritePackets(); }
                finally { writer.ReleaseMutex(); }
            }
            catch (Exception e) { LastError = e.Message; }
            finally { ChannelReady = false; _running = false; }
        }

        private void WritePackets()
        {
            using var map = MemoryMappedFile.CreateOrOpen(_mapName, 6 * sizeof(double));
            using var accessor = map.CreateViewAccessor(0, 6 * sizeof(double));
            var packet = new double[6];
            try
            {
                accessor.WriteArray(0, packet, 0, packet.Length);
                ChannelReady = true;
                var last = new double[6];
                double fade = 0;
                long previous = Stopwatch.GetTimestamp();
                while (_running)
                {
                    long now = Stopwatch.GetTimestamp();
                    PreparePacket(last, packet, now, (now - previous) / (double)Stopwatch.Frequency, ref fade);
                    previous = now;
                    accessor.WriteArray(0, packet, 0, packet.Length);
                    Thread.Sleep(WAIT_TIME);
                }
            }
            finally { accessor.WriteArray(0, new double[6], 0, 6); }
        }
    }
}
