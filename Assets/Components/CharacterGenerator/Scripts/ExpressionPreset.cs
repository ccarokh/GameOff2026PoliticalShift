using System;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>The expressions a capsule face can play (#3516, concept section 2).</summary>
    public enum Expression
    {
        Neutral,
        Bored,
        Annoyed,
        Happy,
        Focused,
        Suspicious,
        Surprised,
        Scared,
        Attack,
        Dizzy,
        KnockedOut,
        Sad,
        Triumph,
        Confused,
    }

    /// <summary>Eyes that stand in for the normal eye for a moment, swapped behind a blink.</summary>
    public enum EyeShape
    {
        Normal,
        /// <summary>^^ - closed happy arcs.</summary>
        Arc,
        Spiral,
        /// <summary>X - knocked out.</summary>
        Cross,
        Stars,
    }

    /// <summary>The small effects round the head (concept: fx).</summary>
    [Flags]
    public enum FaceEffects
    {
        None = 0,
        Yawn = 1 << 0,
        EyeRoll = 1 << 1,
        Vein = 1 << 2,
        Sparkle = 1 << 3,
        Dots = 1 << 4,
        ShiftyEyes = 1 << 5,
        Exclaim = 1 << 6,
        Sweat = 1 << 7,
        Gloom = 1 << 8,
        Shake = 1 << 9,
        Steam = 1 << 10,
        Birds = 1 << 11,
        Stars = 1 << 12,
        Tears = 1 << 13,
        Question = 1 << 14,
        Wander = 1 << 15,
    }

    /// <summary>What the hands do with an expression (concept: hands; arms on the humanoid rig).</summary>
    public enum HandPose
    {
        Relaxed,
        Hanging,
        OnHips,
        Wave,
        Write,
        Chin,
        JazzHands,
        CoverFace,
        Fists,
        RubHead,
        Limp,
        WipeTears,
        ThumbUp,
        ScratchHead,

        /// <summary>
        /// Shaking the water off the hands (#3609): both arms out from the sides of the body,
        /// the mittens flicking up and down fast. Appended at the end: the entries before it must
        /// keep their numbers.
        /// </summary>
        Flick,
    }

    /// <summary>How the body moves with an expression (concept: body).</summary>
    public enum BodyMotion
    {
        Breathe,
        Slump,
        Tap,
        Hop,
        Lean,
        LeanBack,
        Stretch,
        Tremble,
        Stomp,
        Wobble,
        KnockedOut,
        Puff,
        Tilt,

        /// <summary>
        /// Looking nervously from side to side, as if afraid of being caught (#3580): the head
        /// turns left and right, the shoulders follow a little late. The one body motion that
        /// needs a yaw, which is why <see cref="HumanEmote.BodyPose"/> has one since #3580.
        ///
        /// Appended at the end: the value is serialized in the ExpressionPreset assets, so the
        /// entries before it must keep their numbers.
        /// </summary>
        Glance,

        /// <summary>
        /// Shaking the water off (#3609): the shoulders twist quickly to and fro, the head a beat
        /// behind, a little hunched. Appended at the end, like Glance.
        /// </summary>
        ShakeOff,

        /// <summary>
        /// Startled (#3609): a jolt up and back the moment it is shown, the head jerked back
        /// furthest, then holding back, trembling a little. Runs on the time since it was shown
        /// (HumanEmote.RunsFromShow), not on the body's own clock. Appended at the end.
        /// </summary>
        Recoil,
    }

    /// <summary>
    /// One expression as data (#3516, concept section 6 "Emotion als Daten"): the face
    /// parameters, a special eye shape, effects, hand pose and body motion, and the
    /// priority it wins with. Short reactions (a fright) play once for Duration seconds,
    /// then the face falls back to what lies below.
    /// </summary>
    [CreateAssetMenu(menuName = "Political Shift/Expression Preset", fileName = "Expression")]
    public class ExpressionPreset : ScriptableObject
    {
        public Expression Expression;

        [Tooltip("Higher wins when several expressions apply at once (concept: Prio).")]
        public int Priority;

        [Tooltip("A short reaction plays once this long (s), then falls back; 0 = a state that lasts.")]
        [Min(0f)]
        public float Duration;

        public FaceParams Face = FaceParams.Neutral;

        public EyeShape Eyes;

        public FaceEffects Effects;

        public HandPose Hands;

        public BodyMotion Body;

        /// <summary>True if this is a short reaction that falls back on its own.</summary>
        public bool IsShort => Duration > 0f;
    }
}
