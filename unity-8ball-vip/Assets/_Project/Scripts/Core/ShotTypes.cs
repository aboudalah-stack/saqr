using System;
using System.Collections.Generic;

namespace PoolVip.Core
{
    /// <summary>What the player chose for one stroke. This is the only thing sent over the network for a shot.</summary>
    [Serializable]
    public struct ShotInput
    {
        /// <summary>Direction of the cue in radians, measured on the table plane from +X.</summary>
        public double Angle;
        /// <summary>0..1 power bar value.</summary>
        public double Power;
        /// <summary>Horizontal tip offset, -1 (left english) .. +1 (right english).</summary>
        public double SpinSide;
        /// <summary>Vertical tip offset, -1 (draw / back spin) .. +1 (follow / top spin).</summary>
        public double SpinVertical;
        /// <summary>Pocket nominated for the 8-ball (-1 when not required).</summary>
        public int CalledPocket;

        public ShotInput(double angle, double power, double spinSide = 0, double spinVertical = 0, int calledPocket = -1)
        {
            Angle = angle;
            Power = power;
            SpinSide = spinSide;
            SpinVertical = spinVertical;
            CalledPocket = calledPocket;
        }
    }

    public enum ShotEventType { BallBall, BallCushion, Pocketed }

    [Serializable]
    public struct ShotEvent
    {
        public ShotEventType Type;
        public double Time;
        public int BallA;
        public int BallB;      // second ball for BallBall, pocket index for Pocketed, -1 otherwise
        public double Speed;   // impact speed, used for sound volume

        public override string ToString() => $"{Time:F3}s {Type} {BallA} {BallB} v={Speed:F2}";
    }

    /// <summary>Snapshot of every ball for playback.</summary>
    [Serializable]
    public struct BallFrame
    {
        public float X;
        public float Y;
        public float WX;
        public float WY;
        public float WZ;
        public bool Pocketed;
    }

    /// <summary>Complete deterministic result of a shot: playback frames, events and final table.</summary>
    public sealed class ShotRecord
    {
        public ShotInput Input;
        public double FrameInterval;
        public readonly List<BallFrame[]> Frames = new List<BallFrame[]>();
        public readonly List<ShotEvent> Events = new List<ShotEvent>();
        public TableState Final;
        public double Duration;

        public int FirstBallHit
        {
            get
            {
                foreach (var e in Events)
                    if (e.Type == ShotEventType.BallBall && (e.BallA == 0 || e.BallB == 0))
                        return e.BallA == 0 ? e.BallB : e.BallA;
                return -1;
            }
        }

        public List<int> PocketedBalls
        {
            get
            {
                var list = new List<int>();
                foreach (var e in Events)
                    if (e.Type == ShotEventType.Pocketed) list.Add(e.BallA);
                return list;
            }
        }

        public int PocketOf(int ball)
        {
            foreach (var e in Events)
                if (e.Type == ShotEventType.Pocketed && e.BallA == ball) return e.BallB;
            return -1;
        }

        /// <summary>True if any ball touched a cushion after the cue ball's first contact with another ball.</summary>
        public bool CushionAfterFirstContact
        {
            get
            {
                bool contact = false;
                foreach (var e in Events)
                {
                    if (!contact && e.Type == ShotEventType.BallBall && (e.BallA == 0 || e.BallB == 0)) contact = true;
                    else if (contact && e.Type == ShotEventType.BallCushion) return true;
                }
                return false;
            }
        }

        /// <summary>Number of distinct object balls that touched a cushion (used for legal-break checks).</summary>
        public int ObjectBallsToCushion
        {
            get
            {
                var seen = new HashSet<int>();
                foreach (var e in Events)
                    if (e.Type == ShotEventType.BallCushion && e.BallA != 0) seen.Add(e.BallA);
                return seen.Count;
            }
        }
    }
}
