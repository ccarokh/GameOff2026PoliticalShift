using System;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// Every number a face plays an expression with (#3516, concept CapsuleGenerator.html,
    /// sections 1 and 2): brows, lids, pupils, gaze, mouth and the small extras. They are
    /// parameters, not finished faces - every eye, brow and mouth style plays every
    /// expression, and two sets blend smoothly (Lerp).
    ///
    /// The values are in the units of the concept tool, so its presets carry over 1:1:
    /// lengths in concept pixels on a capsule 200 px wide (BrowY, MouthWidth), angles in
    /// radians (BrowAngle, LidAngle), everything else as shares (0..1, some -1..1).
    /// </summary>
    [Serializable]
    public struct FaceParams
    {
        [Tooltip("Brow height (px, negative = up).")]
        public float BrowY;

        [Tooltip("Brow tilt (rad): positive = inner ends down (anger), negative = inner ends up (fear, sadness).")]
        public float BrowAngle;

        [Tooltip("One brow up, the other down (-1..1): mistrust, confusion.")]
        public float BrowAsym;

        [Tooltip("Upper lid closed (0 open .. 1 shut).")]
        public float LidTop;

        [Tooltip("Lower lid up (0 .. 1).")]
        public float LidBottom;

        [Tooltip("Lid tilt (rad): positive = slanted inwards (anger), negative = outer corners down (sadness).")]
        public float LidAngle;

        [Tooltip("One eye more closed than the other (-1..1).")]
        public float LidAsym;

        [Tooltip("Pupil size (1 = normal).")]
        public float Pupil;

        [Tooltip("Eye size (1 = normal).")]
        public float EyeScale;

        [Tooltip("Gaze sideways (-1 left .. 1 right).")]
        public float LookX;

        [Tooltip("Gaze up/down (-1 up .. 1 down).")]
        public float LookY;

        [Tooltip("Mouth width (px).")]
        public float MouthWidth;

        [Tooltip("Mouth curve (-1 frown .. 1 smile).")]
        public float MouthCurve;

        [Tooltip("Mouth open (0 .. 1).")]
        public float MouthOpen;

        [Tooltip("Mouth round, an O (0 .. 1).")]
        public float MouthRound;

        [Tooltip("Wavy mouth (0 .. 1): dizzy, confused, trembling lip.")]
        public float MouthWave;

        [Tooltip("Crooked mouth (-1 .. 1).")]
        public float MouthSkew;

        [Tooltip("Teeth showing (0 .. 1).")]
        public float Teeth;

        [Tooltip("Tongue out (0 .. 1).")]
        public float Tongue;

        [Tooltip("Rosy cheeks (0 .. 1).")]
        public float Blush;

        [Tooltip("Face red with anger (0 .. 1).")]
        public float Flush;

        [Tooltip("Dark shadow over the forehead, fear (0 .. 1).")]
        public float Gloom;

        [Tooltip("Sweat drops (0 .. 1).")]
        public float Sweat;

        [Tooltip("Ears: -1 folded down (fear) .. 1 up (anger).")]
        public float EarAngle;

        [Tooltip("Sunglasses slide down the nose, so the eyes show (0 .. 1).")]
        public float GlassesSlide;

        [Tooltip("Tears (0 .. 1).")]
        public float Tears;

        /// <summary>The resting face of the concept (P0): lids a little down, a slight smile.</summary>
        public static FaceParams Neutral => new()
        {
            LidTop = 0.12f,
            Pupil = 1f,
            EyeScale = 1f,
            MouthWidth = 30f,
            MouthCurve = 0.25f,
        };

        /// <summary>Between <paramref name="a"/> and <paramref name="b"/> (t 0 = a, 1 = b, clamped).</summary>
        public static FaceParams Lerp(FaceParams a, FaceParams b, float t)
        {
            return LerpUnclamped(a, b, Mathf.Clamp01(t));
        }

        /// <summary>As Lerp, but <paramref name="t"/> may go beyond 0..1: a face played stronger (t &gt; 1) or weaker than its preset.</summary>
        public static FaceParams LerpUnclamped(FaceParams a, FaceParams b, float t)
        {
            return new FaceParams
            {
                BrowY = Mathf.LerpUnclamped(a.BrowY, b.BrowY, t),
                BrowAngle = Mathf.LerpUnclamped(a.BrowAngle, b.BrowAngle, t),
                BrowAsym = Mathf.LerpUnclamped(a.BrowAsym, b.BrowAsym, t),
                LidTop = Mathf.LerpUnclamped(a.LidTop, b.LidTop, t),
                LidBottom = Mathf.LerpUnclamped(a.LidBottom, b.LidBottom, t),
                LidAngle = Mathf.LerpUnclamped(a.LidAngle, b.LidAngle, t),
                LidAsym = Mathf.LerpUnclamped(a.LidAsym, b.LidAsym, t),
                Pupil = Mathf.LerpUnclamped(a.Pupil, b.Pupil, t),
                EyeScale = Mathf.LerpUnclamped(a.EyeScale, b.EyeScale, t),
                LookX = Mathf.LerpUnclamped(a.LookX, b.LookX, t),
                LookY = Mathf.LerpUnclamped(a.LookY, b.LookY, t),
                MouthWidth = Mathf.LerpUnclamped(a.MouthWidth, b.MouthWidth, t),
                MouthCurve = Mathf.LerpUnclamped(a.MouthCurve, b.MouthCurve, t),
                MouthOpen = Mathf.LerpUnclamped(a.MouthOpen, b.MouthOpen, t),
                MouthRound = Mathf.LerpUnclamped(a.MouthRound, b.MouthRound, t),
                MouthWave = Mathf.LerpUnclamped(a.MouthWave, b.MouthWave, t),
                MouthSkew = Mathf.LerpUnclamped(a.MouthSkew, b.MouthSkew, t),
                Teeth = Mathf.LerpUnclamped(a.Teeth, b.Teeth, t),
                Tongue = Mathf.LerpUnclamped(a.Tongue, b.Tongue, t),
                Blush = Mathf.LerpUnclamped(a.Blush, b.Blush, t),
                Flush = Mathf.LerpUnclamped(a.Flush, b.Flush, t),
                Gloom = Mathf.LerpUnclamped(a.Gloom, b.Gloom, t),
                Sweat = Mathf.LerpUnclamped(a.Sweat, b.Sweat, t),
                EarAngle = Mathf.LerpUnclamped(a.EarAngle, b.EarAngle, t),
                GlassesSlide = Mathf.LerpUnclamped(a.GlassesSlide, b.GlassesSlide, t),
                Tears = Mathf.LerpUnclamped(a.Tears, b.Tears, t),
            };
        }

        /// <summary>Every value of <paramref name="a"/> plus that of <paramref name="delta"/>: small changes on top of a face (fields left 0 change nothing).</summary>
        public static FaceParams Add(FaceParams a, FaceParams delta)
        {
            return new FaceParams
            {
                BrowY = a.BrowY + delta.BrowY,
                BrowAngle = a.BrowAngle + delta.BrowAngle,
                BrowAsym = a.BrowAsym + delta.BrowAsym,
                LidTop = a.LidTop + delta.LidTop,
                LidBottom = a.LidBottom + delta.LidBottom,
                LidAngle = a.LidAngle + delta.LidAngle,
                LidAsym = a.LidAsym + delta.LidAsym,
                Pupil = a.Pupil + delta.Pupil,
                EyeScale = a.EyeScale + delta.EyeScale,
                LookX = a.LookX + delta.LookX,
                LookY = a.LookY + delta.LookY,
                MouthWidth = a.MouthWidth + delta.MouthWidth,
                MouthCurve = a.MouthCurve + delta.MouthCurve,
                MouthOpen = a.MouthOpen + delta.MouthOpen,
                MouthRound = a.MouthRound + delta.MouthRound,
                MouthWave = a.MouthWave + delta.MouthWave,
                MouthSkew = a.MouthSkew + delta.MouthSkew,
                Teeth = a.Teeth + delta.Teeth,
                Tongue = a.Tongue + delta.Tongue,
                Blush = a.Blush + delta.Blush,
                Flush = a.Flush + delta.Flush,
                Gloom = a.Gloom + delta.Gloom,
                Sweat = a.Sweat + delta.Sweat,
                EarAngle = a.EarAngle + delta.EarAngle,
                GlassesSlide = a.GlassesSlide + delta.GlassesSlide,
                Tears = a.Tears + delta.Tears,
            };
        }
    }
}
