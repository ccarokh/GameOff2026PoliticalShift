namespace PoliticalShift.Characters
{
    /// <summary>
    /// The 14 expressions of the concept (CapsuleGenerator.html, EMOS), value for value: the
    /// source the ExpressionPreset assets are made from (and checked against in the tests).
    /// Only values that differ from FaceParams.Neutral are listed, as in the concept.
    /// </summary>
    public static class ExpressionDefaults
    {
        /// <summary>The fright before the type's reaction lasts this long (s).</summary>
        public const float SurpriseSeconds = 0.3f;

        /// <summary>Fills <paramref name="preset"/> with the concept's values for <paramref name="expression"/>.</summary>
        public static void Apply(ExpressionPreset preset, Expression expression)
        {
            FaceParams f = FaceParams.Neutral;
            preset.Expression = expression;
            preset.Duration = 0f;
            preset.Eyes = EyeShape.Normal;
            preset.Effects = FaceEffects.None;
            switch (expression)
            {
                case Expression.Neutral:
                    Set(preset, 0, HandPose.Relaxed, BodyMotion.Breathe);
                    break;
                case Expression.Bored:
                    f.LidTop = 0.5f; f.LidBottom = 0.05f; f.BrowY = 3f; f.LookY = -0.7f; f.LookX = 0.3f;
                    f.MouthWidth = 22f; f.MouthCurve = -0.05f; f.MouthSkew = 0.3f;
                    preset.Effects = FaceEffects.Yawn;
                    Set(preset, 1, HandPose.Hanging, BodyMotion.Slump);
                    break;
                case Expression.Annoyed:
                    f.LidTop = 0.48f; f.BrowY = 5f; f.BrowAngle = 0.18f;
                    f.MouthWidth = 26f; f.MouthCurve = -0.25f; f.MouthSkew = -0.45f; f.Sweat = 0.25f;
                    preset.Effects = FaceEffects.EyeRoll | FaceEffects.Vein;
                    Set(preset, 2, HandPose.OnHips, BodyMotion.Tap);
                    break;
                case Expression.Happy:
                    f.LidBottom = 0.3f; f.BrowY = -7f; f.BrowAngle = -0.12f;
                    f.MouthWidth = 46f; f.MouthCurve = 1f; f.MouthOpen = 0.5f; f.Teeth = 0.6f; f.Blush = 0.8f;
                    preset.Eyes = EyeShape.Arc;
                    preset.Effects = FaceEffects.Sparkle;
                    Set(preset, 1, HandPose.Wave, BodyMotion.Hop);
                    break;
                case Expression.Focused:
                    f.LidTop = 0.32f; f.LidBottom = 0.18f; f.BrowY = 5f; f.BrowAngle = 0.28f; f.LookY = 0.7f;
                    f.MouthWidth = 18f; f.MouthCurve = 0f; f.Tongue = 0.7f; f.MouthSkew = 0.9f; f.Sweat = 0.3f;
                    Set(preset, 1, HandPose.Write, BodyMotion.Lean);
                    break;
                case Expression.Suspicious:
                    f.LidTop = 0.5f; f.LidBottom = 0.25f; f.LidAsym = 0.25f; f.BrowAsym = 0.9f; f.BrowY = 2f;
                    f.MouthWidth = 22f; f.MouthCurve = -0.3f; f.MouthSkew = 0.55f;
                    preset.Effects = FaceEffects.Dots | FaceEffects.ShiftyEyes;
                    Set(preset, 3, HandPose.Chin, BodyMotion.LeanBack);
                    break;
                case Expression.Surprised:
                    f.EyeScale = 1.3f; f.Pupil = 0.55f; f.LidTop = 0f; f.BrowY = -16f; f.BrowAngle = -0.2f;
                    f.MouthWidth = 20f; f.MouthOpen = 1f; f.MouthRound = 1f; f.GlassesSlide = 1f;
                    preset.Effects = FaceEffects.Exclaim;
                    preset.Duration = SurpriseSeconds;
                    Set(preset, 5, HandPose.JazzHands, BodyMotion.Stretch);
                    break;
                case Expression.Scared:
                    f.EyeScale = 1.22f; f.Pupil = 0.32f; f.LidTop = 0f; f.BrowY = -12f; f.BrowAngle = -0.6f;
                    f.MouthWidth = 42f; f.MouthCurve = -0.6f; f.MouthOpen = 0.5f; f.Teeth = 1f; f.MouthWave = 0.25f;
                    f.Sweat = 1f; f.Gloom = 0.8f; f.EarAngle = -1f; f.GlassesSlide = 1f;
                    preset.Effects = FaceEffects.Sweat | FaceEffects.Gloom | FaceEffects.Shake;
                    Set(preset, 6, HandPose.CoverFace, BodyMotion.Tremble);
                    break;
                case Expression.Attack:
                    f.LidTop = 0.28f; f.LidAngle = 0.6f; f.Pupil = 0.7f; f.BrowY = 7f; f.BrowAngle = 0.75f;
                    f.MouthWidth = 46f; f.MouthCurve = -0.5f; f.MouthOpen = 0.35f; f.Teeth = 1f; f.Flush = 1f; f.EarAngle = 0.6f;
                    preset.Effects = FaceEffects.Vein | FaceEffects.Steam;
                    Set(preset, 7, HandPose.Fists, BodyMotion.Stomp);
                    break;
                case Expression.Dizzy:
                    f.BrowY = -4f; f.BrowAngle = -0.25f;
                    f.MouthWidth = 32f; f.MouthCurve = -0.1f; f.MouthWave = 1f; f.MouthOpen = 0.12f; f.Tongue = 0.25f;
                    preset.Eyes = EyeShape.Spiral;
                    preset.Effects = FaceEffects.Birds;
                    Set(preset, 4, HandPose.RubHead, BodyMotion.Wobble);
                    break;
                case Expression.KnockedOut:
                    f.BrowY = -2f; f.MouthWidth = 26f; f.MouthOpen = 0.5f; f.MouthRound = 0.35f; f.Tongue = 1f; f.MouthCurve = -0.2f;
                    preset.Eyes = EyeShape.Cross;
                    preset.Effects = FaceEffects.Stars;
                    Set(preset, 8, HandPose.Limp, BodyMotion.KnockedOut);
                    break;
                case Expression.Sad:
                    f.LidTop = 0.3f; f.LidAngle = -0.4f; f.BrowY = -6f; f.BrowAngle = -0.65f; f.LookY = 0.4f;
                    f.MouthWidth = 30f; f.MouthCurve = -1f; f.MouthWave = 0.18f; f.Tears = 1f; f.Gloom = 0.5f;
                    preset.Effects = FaceEffects.Tears | FaceEffects.Gloom;
                    Set(preset, 2, HandPose.WipeTears, BodyMotion.Slump);
                    break;
                case Expression.Triumph:
                    f.LidTop = 0.38f; f.LidBottom = 0.12f; f.BrowY = -5f; f.BrowAsym = 0.5f;
                    f.MouthWidth = 40f; f.MouthCurve = 0.85f; f.MouthSkew = 0.6f; f.Blush = 0.35f;
                    preset.Effects = FaceEffects.Sparkle;
                    Set(preset, 2, HandPose.ThumbUp, BodyMotion.Puff);
                    break;
                case Expression.Confused:
                    f.BrowAsym = -0.9f; f.EyeScale = 1.06f; f.LidAsym = -0.15f;
                    f.MouthWidth = 24f; f.MouthWave = 0.5f; f.MouthSkew = 0.4f; f.MouthCurve = 0f;
                    preset.Effects = FaceEffects.Question | FaceEffects.Wander;
                    Set(preset, 2, HandPose.ScratchHead, BodyMotion.Tilt);
                    break;
            }

            preset.Face = f;
        }

        private static void Set(ExpressionPreset preset, int priority, HandPose hands, BodyMotion body)
        {
            preset.Priority = priority;
            preset.Hands = hands;
            preset.Body = body;
        }
    }
}
