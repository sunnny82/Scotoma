using System.Collections;
using System.Collections.Generic;
using Scotoma.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace Scotoma.Core
{
    public sealed class BasementStairCollapseEffect : MonoBehaviour
    {
        private static readonly Quaternion ReleaseRotation = Quaternion.Euler(-4f, 2f, -3f);
        private static readonly Quaternion FallenRotation = Quaternion.Euler(-31f, 8f, -9f);
        private static readonly Vector3 ReleaseOffset = new Vector3(.08f, -.012f, .04f);

        private struct StairPart
        {
            public Transform Transform;
            public Vector3 Position;
            public Quaternion Rotation;
            public Collider Collider;
            public bool HadCollision;
            public Renderer OriginalRenderer;
            public Renderer MovingRenderer;
            public bool WasVisible;
        }

        private readonly List<StairPart> parts = new List<StairPart>(15);
        private BoxCollider walkRamp;
        private Vector3 pivot;
        private Vector3 fallenOffset;
        private Vector3 impactPoint;
        private float previousRampDepth;
        private bool warned;
        private Coroutine motion;
        private ParticleSystem dust;
        private Material dustMaterial;
        private Texture2D dustTexture;

        internal void Initialize(Transform flight, BoxCollider ramp, Transform stairs, float floorHeight)
        {
            walkRamp = ramp;
            Bounds flightBounds = flight.GetComponent<Renderer>().bounds;
            pivot = flightBounds.center;
            AddPart(flight);

            foreach (Transform child in stairs)
            {
                if (child.name != "Stair_Railing_Post" && child.name != "Stair_Steel_Rail") continue;
                Vector3 localPosition = ramp.transform.InverseTransformPoint(child.position) - ramp.center;
                if (Mathf.Abs(localPosition.x) > ramp.size.x * .5f + .20f) continue;
                if (child.position.z < flightBounds.min.z - .10f || child.position.z > flightBounds.max.z + .10f) continue;
                AddPart(child);
            }

            Vector3 lowest = pivot;
            foreach (StairPart part in parts)
            {
                Mesh mesh = part.Transform.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                foreach (Vector3 vertex in mesh.vertices)
                {
                    Vector3 point = RotatePoint(part.Transform.TransformPoint(vertex), FallenRotation);
                    if (point.y < lowest.y) lowest = point;
                }
            }

            fallenOffset = new Vector3(.32f, floorHeight + .025f - lowest.y, .03f);
            impactPoint = lowest + fallenOffset;
            CreateDust();
        }

        private void AddPart(Transform part)
        {
            Collider collision = part.GetComponent<Collider>();
            Renderer original = part.GetComponent<Renderer>();
            Transform moving = part;
            Renderer replacement = null;
            if (original != null && original.isPartOfStaticBatch && collision is BoxCollider box)
            {
                // Batched rails are steel boxes. Keep the authored renderer until the effect starts.
                GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = "Runtime_Collapse_" + part.name;
                rail.hideFlags = HideFlags.DontSave;
                rail.layer = part.gameObject.layer;
                moving = rail.transform;
                moving.SetParent(transform, false);
                moving.localScale = Vector3.Scale(part.lossyScale, box.size);
                moving.SetPositionAndRotation(part.TransformPoint(box.center), part.rotation);
                Collider temporaryCollider = rail.GetComponent<Collider>();
                temporaryCollider.enabled = false;
                Destroy(temporaryCollider);
                replacement = rail.GetComponent<Renderer>();
                replacement.sharedMaterial = original.sharedMaterial;
                replacement.shadowCastingMode = original.shadowCastingMode;
                replacement.receiveShadows = original.receiveShadows;
                replacement.enabled = false;
            }

            parts.Add(new StairPart
            {
                Transform = moving,
                Position = moving.position,
                Rotation = moving.rotation,
                Collider = collision,
                HadCollision = collision != null && collision.enabled,
                OriginalRenderer = original,
                MovingRenderer = replacement,
                WasVisible = original != null && original.enabled
            });
        }

        internal void WarnOnDescent(Vector3 playerPosition)
        {
            if (warned || walkRamp == null) return;

            Vector3 local = walkRamp.transform.InverseTransformPoint(playerPosition) - walkRamp.center;
            bool descending = local.z < previousRampDepth;
            previousRampDepth = local.z;
            if (!descending || Mathf.Abs(local.x) > walkRamp.size.x * .5f + .14f ||
                local.y < -.22f || local.y > .38f || local.z > -walkRamp.size.z * .22f || local.z < -walkRamp.size.z * .53f) return;

            warned = true;
            ShowMovingRails(true);
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.BumpMetal, pivot, .68f, 11f, .86f, .96f);
            motion = StartCoroutine(Rattle());
        }

        private IEnumerator Rattle()
        {
            const float duration = .28f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                float progress = elapsed / duration;
                float tremor = Mathf.Sin(progress * Mathf.PI * 6f) * Mathf.Sin(progress * Mathf.PI);
                ApplyPose(Quaternion.Euler(.45f * tremor, 0f, 1.15f * tremor), Vector3.up * (.008f * tremor));
                yield return null;
            }

            ApplyPose(Quaternion.identity, Vector3.zero);
            ShowMovingRails(false);
            motion = null;
        }

        internal void Collapse(bool animate)
        {
            StopMotion();
            ShowMovingRails(true);
            foreach (StairPart part in parts)
            {
                if (part.Collider != null) part.Collider.enabled = false;
            }

            if (animate)
            {
                motion = StartCoroutine(Fall());
                return;
            }

            ApplyPose(FallenRotation, fallenOffset);
        }

        private IEnumerator Fall()
        {
            const float releaseDuration = .11f;
            const float fallDuration = .42f;
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.BumpMetal, pivot, .82f, 18f, .70f, .80f);
            for (float elapsed = 0f; elapsed < releaseDuration; elapsed += Time.deltaTime)
            {
                float progress = Mathf.SmoothStep(0f, 1f, elapsed / releaseDuration);
                ApplyPose(Quaternion.Slerp(Quaternion.identity, ReleaseRotation, progress), ReleaseOffset * progress);
                yield return null;
            }

            for (float elapsed = 0f; elapsed < fallDuration; elapsed += Time.deltaTime)
            {
                float progress = elapsed / fallDuration;
                ApplyPose(Quaternion.Slerp(ReleaseRotation, FallenRotation, progress),
                    Vector3.Lerp(ReleaseOffset, fallenOffset, progress * progress));
                yield return null;
            }

            ApplyPose(FallenRotation, fallenOffset);
            ScotomaAudioManager.Instance?.PlaySfx3D(ScotomaSfxId.StairCollapse, impactPoint, 1f, 26f, .94f, 1.04f);
            if (dust != null) dust.Play();
            motion = null;
        }

        private Vector3 RotatePoint(Vector3 point, Quaternion rotation)
        {
            return pivot + rotation * (point - pivot);
        }

        private void ApplyPose(Quaternion rotation, Vector3 offset)
        {
            foreach (StairPart part in parts)
            {
                if (part.Transform == null) continue;
                part.Transform.SetPositionAndRotation(RotatePoint(part.Position, rotation) + offset, rotation * part.Rotation);
            }
        }

        private void ShowMovingRails(bool moving)
        {
            foreach (StairPart part in parts)
            {
                if (part.MovingRenderer == null) continue;
                part.MovingRenderer.enabled = moving && part.WasVisible;
                if (part.OriginalRenderer != null) part.OriginalRenderer.enabled = !moving && part.WasVisible;
            }
        }

        internal void ResetVisuals()
        {
            StopMotion();
            warned = false;
            previousRampDepth = 0f;
            ApplyPose(Quaternion.identity, Vector3.zero);
            ShowMovingRails(false);
            foreach (StairPart part in parts)
            {
                if (part.Collider != null) part.Collider.enabled = part.HadCollision;
            }
        }

        private void StopMotion()
        {
            if (motion != null) StopCoroutine(motion);
            motion = null;
            if (dust != null) dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void CreateDust()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return;

            // The soft mask fades into the existing stairwell lighting.
            const int size = 32;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 point = new Vector2(x, y) * (2f / (size - 1)) - Vector2.one;
                    float edge = Mathf.Clamp01(1f - point.sqrMagnitude);
                    float noise = Mathf.Lerp(.60f, 1f, Mathf.PerlinNoise(x * .23f, y * .23f));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * edge * edge * noise));
                }
            }

            dustTexture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            { name = "Runtime Stair Dust Mask", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            dustTexture.SetPixels32(pixels);
            dustTexture.Apply(false, true);
            dustMaterial = new Material(shader) { name = "Runtime Stair Dust", hideFlags = HideFlags.DontSave, renderQueue = (int)RenderQueue.Transparent };
            dustMaterial.SetTexture("_BaseMap", dustTexture);
            dustMaterial.SetFloat("_Surface", 1f);
            dustMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            dustMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            dustMaterial.SetFloat("_ZWrite", 0f);
            dustMaterial.SetOverrideTag("RenderType", "Transparent");
            dustMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            GameObject emitter = new GameObject("Runtime_Stair_Impact_Dust") { hideFlags = HideFlags.DontSave };
            emitter.SetActive(false);
            emitter.transform.SetParent(transform, false);
            emitter.transform.position = new Vector3(pivot.x + fallenOffset.x, impactPoint.y + .10f, pivot.z + fallenOffset.z);
            dust = emitter.AddComponent<ParticleSystem>();
            var main = dust.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = .85f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.48f, .78f);
            main.startSize = new ParticleSystem.MinMaxCurve(.18f, .37f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.42f, .92f);
            main.startColor = new Color(.64f, .58f, .49f, .50f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 26;

            var emission = dust.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)24) });
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(.92f, .04f, 2.24f);
            shape.randomDirectionAmount = .7f;
            var fade = dust.colorOverLifetime;
            fade.enabled = true;
            fade.color = new ParticleSystem.MinMaxGradient(new Gradient
            {
                colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(.30f, 0f), new GradientAlphaKey(1f, .18f), new GradientAlphaKey(0f, 1f) }
            });
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = dustMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            emitter.SetActive(true);
        }

        private void OnDestroy()
        {
            ResetVisuals();
            if (dustMaterial != null) Destroy(dustMaterial);
            if (dustTexture != null) Destroy(dustTexture);
        }
    }
}
