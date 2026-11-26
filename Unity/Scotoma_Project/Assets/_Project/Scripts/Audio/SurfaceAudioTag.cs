using UnityEngine;

namespace Scotoma.Audio
{
    /// <summary>바닥 콜라이더 또는 그 부모에 지정하는 발걸음 재질. 위치·씬 이름과 독립적이다.</summary>
    [DisallowMultipleComponent]
    public sealed class SurfaceAudioTag : MonoBehaviour
    {
        public enum SurfaceKind { Tile, Metal, Concrete, Mat }

        [SerializeField] private SurfaceKind surface = SurfaceKind.Tile;

        public SurfaceKind Surface => surface;

        public static ScotomaSfxId ResolveFootstep(Collider collider)
        {
            SurfaceAudioTag tag = collider != null ? collider.GetComponentInParent<SurfaceAudioTag>() : null;
            switch (tag != null ? tag.Surface : SurfaceKind.Tile)
            {
                case SurfaceKind.Metal: return ScotomaSfxId.FootstepMetal;
                case SurfaceKind.Concrete: return ScotomaSfxId.FootstepConcrete;
                case SurfaceKind.Mat: return ScotomaSfxId.FootstepMat;
                default: return ScotomaSfxId.FootstepTile;
            }
        }
    }
}
