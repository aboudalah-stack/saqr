namespace PoolVip.Core
{
    /// <summary>
    /// Physical constants for the table and balls (SI units: metres, kilograms, seconds).
    /// Values follow published measurements for an 8 ft table with standard 57.15 mm balls.
    /// </summary>
    public sealed class PoolConfig
    {
        // ---------- Table (playing surface, cushion nose to cushion nose) ----------
        public double TableLength = 2.24;
        public double TableWidth = 1.12;
        public double CornerPocketMouth = 0.116;   // distance between corner jaw tips
        public double SidePocketMouth = 0.130;     // distance between side jaw tips
        public double JawLength = 0.075;           // length of the angled pocket jaws
        public double CornerCaptureRadius = 0.040;
        public double SideCaptureRadius = 0.042;

        // ---------- Balls ----------
        public double BallRadius = 0.028575;
        public double BallMass = 0.17;

        // ---------- Friction / restitution ----------
        public double Gravity = 9.81;
        public double SlidingFriction = 0.20;      // cloth, while the contact point slips
        public double RollingFriction = 0.010;     // cloth rolling resistance
        public double SpinningFriction = 0.0127;   // decay of vertical-axis spin
        public double BallRestitution = 0.95;
        public double BallFriction = 0.06;         // ball-ball contact friction (cut throw)
        public double CushionRestitution = 0.82;
        public double CushionFriction = 0.21;
        /// <summary>Share of the "into the cushion" roll that survives a rebound (follow/draw off rails).</summary>
        public double CushionSpinRetention = 0.35;

        // ---------- Cue ----------
        public double MinShotSpeed = 0.25;
        public double MaxShotSpeed = 9.0;
        /// <summary>Largest cue tip offset from centre, as a fraction of the radius (beyond this a real cue miscues).</summary>
        public double MaxTipOffset = 0.5;

        // ---------- Integration ----------
        public double TimeStep = 1.0 / 2000.0;
        public double MaxSimulationTime = 40.0;
        public double FrameInterval = 1.0 / 60.0;
        public double StopSpeed = 0.004;
        public double StopSpin = 0.4;

        public double HalfLength => TableLength * 0.5;
        public double HalfWidth => TableWidth * 0.5;

        public static PoolConfig Default => new PoolConfig();

        /// <summary>Maps a 0..1 power bar value to a ball speed (slightly curved so soft shots are easy to control).</summary>
        public double PowerToSpeed(double power)
        {
            if (power < 0) power = 0;
            if (power > 1) power = 1;
            return MinShotSpeed + (MaxShotSpeed - MinShotSpeed) * System.Math.Pow(power, 1.6);
        }
    }
}
