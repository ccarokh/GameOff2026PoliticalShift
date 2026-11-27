using System;
using NUnit.Framework;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// The 14 expressions of the concept as data (#3516): values and priorities as in
    /// CapsuleGenerator.html, every expression different from the others, and two faces
    /// blend smoothly.
    /// </summary>
    public class ExpressionPresetTests
    {
        [Test]
        public void EveryExpression_HasItsConceptValues()
        {
            ExpressionPreset preset = ScriptableObject.CreateInstance<ExpressionPreset>();
            try
            {
                ExpressionDefaults.Apply(preset, Expression.Attack);
                Assert.AreEqual(7, preset.Priority);
                Assert.AreEqual(0.75f, preset.Face.BrowAngle, 1e-5f);
                Assert.AreEqual(1f, preset.Face.Teeth, 1e-5f);
                Assert.AreEqual(HandPose.Fists, preset.Hands);

                ExpressionDefaults.Apply(preset, Expression.Happy);
                Assert.AreEqual(EyeShape.Arc, preset.Eyes);
                Assert.AreEqual(1f, preset.Face.MouthCurve, 1e-5f);
                Assert.AreEqual(0.12f, preset.Face.LidTop, 1e-5f, "unlisted values stay neutral");

                ExpressionDefaults.Apply(preset, Expression.KnockedOut);
                Assert.AreEqual(8, preset.Priority, "KO beats everything");
                Assert.AreEqual(EyeShape.Cross, preset.Eyes);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(preset);
            }
        }

        [Test]
        public void Priorities_AsInTheConcept()
        {
            var expected = new (Expression, int)[]
            {
                (Expression.Neutral, 0), (Expression.Bored, 1), (Expression.Happy, 1), (Expression.Focused, 1),
                (Expression.Annoyed, 2), (Expression.Confused, 2), (Expression.Sad, 2), (Expression.Triumph, 2),
                (Expression.Suspicious, 3), (Expression.Dizzy, 4), (Expression.Surprised, 5), (Expression.Scared, 6),
                (Expression.Attack, 7), (Expression.KnockedOut, 8),
            };
            Assert.AreEqual(Enum.GetValues(typeof(Expression)).Length, expected.Length, "all 14");
            ExpressionPreset preset = ScriptableObject.CreateInstance<ExpressionPreset>();
            try
            {
                foreach ((Expression expression, int priority) in expected)
                {
                    ExpressionDefaults.Apply(preset, expression);
                    Assert.AreEqual(priority, preset.Priority, expression.ToString());
                    Assert.AreEqual(expression, preset.Expression);
                    Assert.AreEqual(expression == Expression.Surprised, preset.IsShort, "only the fright is a short reaction");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(preset);
            }
        }

        [Test]
        public void EveryExpression_LooksDifferent()
        {
            var faces = new FaceParams[Enum.GetValues(typeof(Expression)).Length];
            var eyes = new EyeShape[faces.Length];
            ExpressionPreset preset = ScriptableObject.CreateInstance<ExpressionPreset>();
            try
            {
                foreach (Expression expression in Enum.GetValues(typeof(Expression)))
                {
                    ExpressionDefaults.Apply(preset, expression);
                    faces[(int)expression] = preset.Face;
                    eyes[(int)expression] = preset.Eyes;
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(preset);
            }

            for (int a = 0; a < faces.Length; a++)
            {
                for (int b = a + 1; b < faces.Length; b++)
                {
                    bool same = faces[a].Equals(faces[b]) && eyes[a] == eyes[b];
                    Assert.IsFalse(same, $"{(Expression)a} and {(Expression)b}");
                }
            }
        }

        [Test]
        public void Lerp_BlendsEveryValue_AndClamps()
        {
            FaceParams neutral = FaceParams.Neutral;
            var angry = new FaceParams { BrowAngle = 0.8f, MouthWidth = 46f, Teeth = 1f, Pupil = 0.7f, EyeScale = 1f, Tears = 1f };
            FaceParams half = FaceParams.Lerp(neutral, angry, 0.5f);
            Assert.AreEqual(0.4f, half.BrowAngle, 1e-5f);
            Assert.AreEqual(38f, half.MouthWidth, 1e-5f);
            Assert.AreEqual(0.85f, half.Pupil, 1e-5f);
            Assert.AreEqual(0.5f, half.Tears, 1e-5f);
            Assert.AreEqual(angry, FaceParams.Lerp(neutral, angry, 3f), "clamped at 1");
            Assert.AreEqual(neutral, FaceParams.Lerp(neutral, angry, -1f), "clamped at 0");
        }
    }
}
