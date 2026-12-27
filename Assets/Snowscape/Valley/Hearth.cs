using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Snowscape
{
    internal static class Hearth
    {
        internal static void Apply(Scene scene, MeshRenderer[] scenery)
        {
            var material = Resources.Load<Material>("Snowscape/Hearth");
            if (!material || !material.shader || !material.shader.isSupported) return;
            foreach (var renderer in scenery)
            {
                if (!renderer || renderer.gameObject.scene != scene) continue;
                if (renderer.name != "CampfireBurning" && renderer.name != "CampfireBurning (1)") continue;
                // Keep the original parent light, audio, transforms and gameplay components.
                var fire = renderer.transform.Find("Fire");
                if (!fire) continue;
                Configure(fire.Find("FireParticles"), material, false);
                Configure(fire.Find("SnokeParticles"), material, true);
            }
        }

        private static void Configure(Transform emitter, Material material, bool sparks)
        {
            if (!emitter || !emitter.TryGetComponent<ParticleSystem>(out var ps) ||
                !emitter.TryGetComponent<ParticleSystemRenderer>(out var draw)) return;
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 2f;
            main.startDelay = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.cullingMode = ParticleSystemCullingMode.Pause;
            main.maxParticles = sparks ? 16 : 24;
            main.startLifetime = sparks ? new ParticleSystem.MinMaxCurve(.6f, 1.54f)
                : new ParticleSystem.MinMaxCurve(.48f, .87f);
            main.startSpeed = sparks ? new ParticleSystem.MinMaxCurve(.76f, 1.46f)
                : new ParticleSystem.MinMaxCurve(.65f, 1.13f);
            main.gravityModifier = 0f;
            main.startSize3D = true;
            main.startSizeX = sparks ? new ParticleSystem.MinMaxCurve(.025f, .064f)
                : new ParticleSystem.MinMaxCurve(.28f, .52f);
            main.startSizeY = sparks ? new ParticleSystem.MinMaxCurve(.044f, .092f)
                : new ParticleSystem.MinMaxCurve(.52f, .94f);
            main.startSizeZ = 1f;
            main.startRotation3D = false;
            main.startRotation = new ParticleSystem.MinMaxCurve(-.18f, .18f);
            // Red encodes an independent phase, green selects the ember profile.
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0, sparks ? 1 : 0, 0),
                new Color(1, sparks ? 1 : 0, 0));
            var emission = ps.emission;
            emission.enabled = true;
            emission.burstCount = 0;
            emission.rateOverDistance = 0;
            emission.rateOverTime = sparks ? 7f : 23f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            // Local +Z points up in both original campfires.
            shape.position = new Vector3(0, -.08f, sparks ? -.12f : .055f);
            shape.scale = Vector3.one;
            shape.rotation = Vector3.zero;
            shape.radius = sparks ? .15f : .178f;
            shape.radiusThickness = 1;
            shape.angle = sparks ? 16 : 5;
            var rotation = ps.rotationOverLifetime;
            rotation.enabled = false;
            var bySpeed = ps.colorBySpeed;
            bySpeed.enabled = false;
            var force = ps.forceOverLifetime;
            force.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = false;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
                new Keyframe(0, .73f), new Keyframe(.26f, 1), new Keyframe(1, .18f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            // The shader uses alpha as remaining life and fades both ends of the curve.
            var life = new Gradient();
            life.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            color.color = life;
            draw.sharedMaterial = material;
            draw.renderMode = ParticleSystemRenderMode.Billboard;
            draw.alignment = ParticleSystemRenderSpace.View;
            draw.allowRoll = false;
            draw.maxParticleSize = .8f;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            draw.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            draw.SetActiveVertexStreams(new List<ParticleSystemVertexStream> {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV });
            ps.Simulate(1.6f, false, true, true);
            ps.Play(false);
        }
    }
}
