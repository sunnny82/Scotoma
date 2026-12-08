using System;
using UnityEngine;

namespace Scotoma.Core
{
    internal sealed class TwoBoneLimb
    {
        private readonly Transform upper, lower;
        private Quaternion upperRest, lowerRest, endRest;

        private TwoBoneLimb(Transform upper, Transform lower, Transform end)
        {
            this.upper = upper;
            this.lower = lower;
            End = end;
            StoreRestPose();
        }

        internal Transform End { get; }
        internal Vector3 StartPosition => upper.position;
        internal Vector3 JointPosition => lower.position;
        internal float Reach => Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, End.position);

        internal static TwoBoneLimb Find(Transform[] bones, string upperName, string lowerName, string endName)
        {
            Transform upper = Array.Find(bones, bone => bone.name == upperName);
            Transform lower = Array.Find(bones, bone => bone.name == lowerName);
            Transform end = Array.Find(bones, bone => bone.name == endName);
            return upper != null && lower != null && end != null ? new TwoBoneLimb(upper, lower, end) : null;
        }

        internal void StoreRestPose()
        {
            upperRest = upper.localRotation;
            lowerRest = lower.localRotation;
            endRest = End.localRotation;
        }

        internal void Reset()
        {
            upper.localRotation = upperRest;
            lower.localRotation = lowerRest;
            End.localRotation = endRest;
        }

        internal void Solve(Vector3 goal, Vector3 bend)
        {
            Vector3 from = upper.position;
            Vector3 offset = goal - from;
            if (offset.sqrMagnitude < 0.0001f) return;
            Vector3 direction = offset.normalized;
            float first = Vector3.Distance(from, lower.position);
            float second = Vector3.Distance(lower.position, End.position);
            float reach = Mathf.Clamp(offset.magnitude, Mathf.Abs(first - second) + 0.001f, first + second - 0.001f);
            float along = (first * first - second * second + reach * reach) / (2f * reach);
            float height = Mathf.Sqrt(Mathf.Max(0f, first * first - along * along));
            Vector3 joint = from + direction * along + Vector3.ProjectOnPlane(bend, direction).normalized * height;
            upper.rotation = Quaternion.FromToRotation(lower.position - from, joint - from) * upper.rotation;
            Vector3 endpoint = from + direction * reach;
            lower.rotation = Quaternion.FromToRotation(End.position - lower.position, endpoint - lower.position) * lower.rotation;
        }
    }
}
