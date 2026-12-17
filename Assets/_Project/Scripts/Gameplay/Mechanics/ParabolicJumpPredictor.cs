using UnityEngine;

namespace HijackHighway.Gameplay.Mechanics
{
    /// <summary>
    /// Utility class for calculating parabolic jump arcs and predicting target vehicle positions.
    /// Solves the moving target interception problem for seamless vehicle jumping.
    /// </summary>
    public static class ParabolicJumpPredictor
    {
        /// <summary>
        /// Predicts where the target vehicle will be after jumpDuration seconds.
        /// </summary>
        public static Vector3 PredictTargetPosition(Vector3 currentTargetPos, Vector3 targetVelocity, float jumpDuration)
        {
            return currentTargetPos + (targetVelocity * jumpDuration);
        }

        /// <summary>
        /// Computes the 3D position on a parabolic arc at normalized time t (0.0f to 1.0f).
        /// </summary>
        /// <param name="startPos">Starting position (Player's current position)</param>
        /// <param name="endPos">Target landing position</param>
        /// <param name="arcHeight">Peak height of the parabola arc in meters</param>
        /// <param name="t">Normalized time factor between 0.0f and 1.0f</param>
        public static Vector3 EvaluateParabola(Vector3 startPos, Vector3 endPos, float arcHeight, float t)
        {
            t = Mathf.Clamp01(t);

            // Linear position interpolation
            Vector3 linearPos = Vector3.Lerp(startPos, endPos, t);

            // Parabolic height offset: h * 4 * t * (1 - t) reaches peak 'h' at t = 0.5f
            float heightOffset = arcHeight * 4.0f * t * (1.0f - t);

            return new Vector3(linearPos.x, linearPos.y + heightOffset, linearPos.z);
        }

        /// <summary>
        /// Computes tangent direction vector for rotating the character naturally along the jump arc.
        /// </summary>
        public static Vector3 EvaluateTangent(Vector3 startPos, Vector3 endPos, float arcHeight, float t, float delta = 0.01f)
        {
            float t1 = Mathf.Clamp01(t);
            float t2 = Mathf.Clamp01(t + delta);

            Vector3 p1 = EvaluateParabola(startPos, endPos, arcHeight, t1);
            Vector3 p2 = EvaluateParabola(startPos, endPos, arcHeight, t2);

            return (p2 - p1).normalized;
        }
    }
}
