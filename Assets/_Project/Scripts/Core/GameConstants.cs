namespace HijackHighway.Core
{
    /// <summary>
    /// Centralized game constants for tags, layers, highway dimensions, and casual pacing defaults.
    /// </summary>
    public static class GameConstants
    {
        // Performance
        public const int TARGET_FRAME_RATE = 60;

        // Tags
        public const string TAG_PLAYER = "Player";
        public const string TAG_VEHICLE = "Vehicle";
        public const string TAG_ROAD_CHUNK = "RoadChunk";

        // Layers
        public const string LAYER_PLAYER = "Player";
        public const string LAYER_VEHICLE = "Vehicle";
        public const string LAYER_GROUND = "Ground";

        // Casual Pacing & Aiming Defaults
        public const float DEFAULT_SLOWMO_TIMESCALE = 0.22f;
        public const float DEFAULT_FIXED_DELTA_TIME = 0.02f;
        public const float JUMP_DURATION_SECONDS = 0.72f;

        // Narrowed from 48 deg to 19 deg (~1.3 lanes wide) so player must steer behind/beside target car!
        public const float CONE_SWEEP_ANGLE_DEGREES = 19.0f;
        public const float CONE_SWEEP_RADIUS_METERS = 26.0f;

        // Minimum riding rhythm after landing before next jump is allowed (prevents mindless jump-spam)
        public const float POST_LANDING_JUMP_COOLDOWN = 1.15f;

        // Wide 4-Lane Highway Configuration (3.8m spacing per lane, ~18.5m total asphalt width)
        public const float ROAD_WIDTH_MULTIPLIER = 1.65f;
        public const float ROADSIDE_PROP_SHIFT_X = 4.8f;
        public const float HIGHWAY_STEER_LIMIT_X = 6.8f;
        public static readonly float[] LANE_X_POSITIONS = new float[] { -5.7f, -1.9f, 1.9f, 5.7f };
    }
}
