using UnityEngine;

namespace PoliticalShift.Tools
{
    /**
     * The water of the water pistol (#3548), made of particle systems in code, all with
     * the droplet material of ToolModels (without it there is no water to see, but
     * everything works):
     *
     * - CreateStream: the stream out of the muzzle, running for as long as the button is held
     *   (Spray). Its droplets die on the first solid thing they meet (#3552), so no stream runs
     *   through a wall or the dressing mirror.
     * - Splash: a burst of droplets where the stream hits, gone by itself.
     * - AddDrips: a wet voter drips on its way home.
     */
    public static class WaterEffects
    {
        /// <summary>Speed of the droplets of the stream (m/s) - with StreamSeconds of life they fly about 6 m.</summary>
        public const float StreamSpeed = 13f;

        public const float StreamSeconds = 0.48f;

        private static readonly Color Water = new(0.6f, 0.85f, 1f, 0.85f);

        private static Material Material
        {
            get
            {
                ToolModels models = ToolModels.Instance;
                return models != null ? models.WaterMaterial : null;
            }
        }

        /// <summary>The stream, at <paramref name="parent"/> (the muzzle), spraying along its forward.</summary>
        public static ParticleSystem CreateStream(Transform parent)
        {
            ParticleSystem stream = Create("Water Stream", parent, Vector3.zero);
            var main = stream.main;
            main.duration = 1f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(StreamSeconds * 0.85f, StreamSeconds);
            main.startSpeed = new ParticleSystem.MinMaxCurve(StreamSpeed * 0.92f, StreamSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.07f);
            main.gravityModifier = 0.9f;
            main.maxParticles = 240;

            var emission = stream.emission;
            emission.rateOverTime = 480f;

            var shape = stream.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 2.5f;
            shape.radius = 0.004f;

            // The droplets end where they meet something solid - a wall, a voter, the glass of the
            // dressing mirror - instead of flying on through it (#3552): the splash is there.
            var collision = stream.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.High;
            collision.collidesWith = ToolModels.SolidMask;
            collision.lifetimeLoss = 1f;
            collision.bounce = 0f;
            collision.dampen = 1f;
            collision.radiusScale = 0.5f;
            collision.enableDynamicColliders = true;

            // Stretched along the flight: a stream of streaks, not a cloud of dots.
            var renderer = stream.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.025f;
            renderer.lengthScale = 1.2f;
            return stream;
        }

        /// <summary>
        /// Turns the stream on (it sprays until turned off) or off - the droplets in the air
        /// fly on and land.
        /// </summary>
        public static void Spray(ParticleSystem stream, bool on)
        {
            if (stream == null)
            {
                return;
            }

            if (on)
            {
                if (!stream.isEmitting)
                {
                    stream.Play(true);
                }
            }
            else
            {
                stream.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        /// <summary>A burst of droplets at <paramref name="position"/>, thrown back along <paramref name="normal"/>; removes itself.</summary>
        public static void Splash(Vector3 position, Vector3 normal)
        {
            ParticleSystem splash = Create("Water Splash", null, position);
            if (normal.sqrMagnitude > 1e-6f)
            {
                splash.transform.rotation = Quaternion.LookRotation(normal);
            }

            var main = splash.main;
            main.duration = 0.1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.gravityModifier = 1.4f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = splash.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 26) });

            var shape = splash.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 55f;
            shape.radius = 0.08f;
            splash.Play(true);
        }

        /// <summary>Drips falling from a wet voter of <paramref name="height"/> m until it is gone.</summary>
        public static void AddDrips(Transform voter, float height)
        {
            if (voter == null || voter.Find("Water Drips") != null)
            {
                return;
            }

            ParticleSystem drips = Create("Water Drips", voter, new Vector3(0f, Mathf.Max(0.5f, height * 0.85f), 0f));
            drips.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var main = drips.main;
            main.loop = true;
            main.startLifetime = 0.8f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.07f);
            main.startSpeed = 0.2f;
            main.gravityModifier = 1f;
            main.maxParticles = 80;

            var emission = drips.emission;
            emission.rateOverTime = 30f;

            var shape = drips.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.22f;
            drips.Play(true);
        }

        private static ParticleSystem Create(string name, Transform parent, Vector3 position)
        {
            var go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
                go.transform.localPosition = position;
            }
            else
            {
                go.transform.position = position;
            }

            // AddComponent plays at once with the default settings: stop first, then set up.
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = Water;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (Material == null)
            {
                renderer.enabled = false;
            }

            return system;
        }
    }
}
