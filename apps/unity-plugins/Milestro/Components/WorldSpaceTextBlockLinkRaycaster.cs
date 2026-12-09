using System;
using Milestro.Components.Internal;
using Milestro.Events;
using Milestro.Util;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace Milestro.Components
{
    /// <summary>
    /// Raycasts 3D world-space rays against a <see cref="WorldSpaceTextBlock"/> quad (analytically on local <c>Z = 0</c>
    /// or via an attached <see cref="Collider"/>) and resolves rich-text hyperlink hits.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(WorldSpaceTextBlock))]
    [AddComponentMenu("Milestro/World Space Text Block Link Raycaster")]
    public sealed class WorldSpaceTextBlockLinkRaycaster : MonoBehaviour, IPointerClickHandler
    {
        private const float ParallelPlaneEpsilon = 1e-7f;

        [SerializeField]
        private UnityEvent<string>? m_onLinkClicked = new UnityEvent<string>();

        [SerializeField]
        private LinkClickedEvent? m_onLinkActivated = new LinkClickedEvent();

        [SerializeField]
        private bool m_ignoreBackface;

        [NonSerialized] private WorldSpaceTextBlock? worldTextBlockCache;

        /// <summary>
        /// Invoked with the link <c>href</c> when a link is clicked via <see cref="IPointerClickHandler"/>
        /// or <see cref="TryClickLink"/>.
        /// </summary>
        public UnityEvent<string> onLinkClicked => m_onLinkClicked ??= new UnityEvent<string>();

        /// <summary>
        /// Invoked with both <c>href</c> and <c>id</c> when a link is clicked.
        /// </summary>
        public LinkClickedEvent onLinkActivated => m_onLinkActivated ??= new LinkClickedEvent();

        public bool ignoreBackface
        {
            get => m_ignoreBackface;
            set => m_ignoreBackface = value;
        }

        /// <summary>
        /// Intersects <paramref name="worldRay"/> against the <see cref="WorldSpaceTextBlock"/> quad and converts the
        /// hit into texture pixel coordinates <c>(px, py)</c> where <c>(0, 0)</c> is top-left.
        /// </summary>
        public bool TryRaycastToTexturePoint(Ray worldRay,
            out Vector2 texturePixelPoint,
            float maxDistance = float.PositiveInfinity)
        {
            return TryRaycastQuad(worldRay, maxDistance, out texturePixelPoint, out _);
        }

        /// <summary>
        /// Intersects <paramref name="worldRay"/> against the <see cref="WorldSpaceTextBlock"/> quad and tests
        /// whether a rich-text hyperlink covers the hit point.
        /// </summary>
        public bool TryRaycastLink(Ray worldRay,
            out string href,
            out string id,
            float maxDistance = float.PositiveInfinity)
        {
            href = "";
            id = "";
            if (!isActiveAndEnabled)
            {
                return false;
            }

            if (!TryRaycastQuad(worldRay, maxDistance, out _, out var normalizedPoint))
            {
                return false;
            }

            return TryResolveLinkAtNormalizedPoint(normalizedPoint, out href, out id);
        }

        /// <summary>
        /// Raycasts <paramref name="worldRay"/> and invokes <see cref="onLinkClicked"/> when a link is hit.
        /// </summary>
        public bool TryClickLink(Ray worldRay,
            out string href,
            out string id,
            float maxDistance = float.PositiveInfinity)
        {
            if (!TryRaycastLink(worldRay, out href, out id, maxDistance))
            {
                return false;
            }

            InvokeLinkClicked(href, id);
            return true;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData == null ||
                !isActiveAndEnabled ||
                eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            var block = WorldSpaceTextBlockComponent();
            if (block == null || !block.isActiveAndEnabled)
            {
                return;
            }

            var eventCamera = eventData.pressEventCamera != null
                ? eventData.pressEventCamera
                : eventData.enterEventCamera;

            if (eventCamera != null)
            {
                var ray = eventCamera.ScreenPointToRay(eventData.position);
                if (TryRaycastLink(ray, out var rayHref, out var rayId))
                {
                    InvokeLinkClicked(rayHref, rayId);
                    return;
                }
            }

            var raycast = eventData.pointerCurrentRaycast.gameObject != null
                ? eventData.pointerCurrentRaycast
                : eventData.pointerPressRaycast;
            if (raycast.gameObject == null)
            {
                return;
            }

            var localHit = block.transform.InverseTransformPoint(raycast.worldPosition);
            if (block.TryLocalQuadPointToOutput(new Vector2(localHit.x, localHit.y), out _, out var normalizedPoint) &&
                TryResolveLinkAtNormalizedPoint(normalizedPoint, out var worldHref, out var worldId))
            {
                InvokeLinkClicked(worldHref, worldId);
            }
        }

        private bool TryRaycastQuad(Ray worldRay,
            float maxDistance,
            out Vector2 texturePixelPoint,
            out Vector2 normalizedPoint)
        {
            texturePixelPoint = default;
            normalizedPoint = default;

            if (!isActiveAndEnabled ||
                float.IsNaN(maxDistance) ||
                maxDistance <= 0f ||
                !FloatUtil.IsFinite(worldRay.origin.x) ||
                !FloatUtil.IsFinite(worldRay.origin.y) ||
                !FloatUtil.IsFinite(worldRay.origin.z) ||
                !FloatUtil.IsFinite(worldRay.direction.x) ||
                !FloatUtil.IsFinite(worldRay.direction.y) ||
                !FloatUtil.IsFinite(worldRay.direction.z))
            {
                return false;
            }

            var directionMagnitude = worldRay.direction.magnitude;
            if (directionMagnitude <= ParallelPlaneEpsilon)
            {
                return false;
            }

            var block = WorldSpaceTextBlockComponent();
            if (block == null || !block.isActiveAndEnabled)
            {
                return false;
            }

            var unitWorldDirection = worldRay.direction / directionMagnitude;
            var normalizedRay = new Ray(worldRay.origin, unitWorldDirection);

            // Prefer attached active Collider hit when present, falling back to exact analytic ray-quad intersection.
            if (block.TryGetComponent<Collider>(out var attachedCollider) &&
                attachedCollider.enabled &&
                attachedCollider.Raycast(normalizedRay, out var colliderHit, maxDistance))
            {
                var colliderLocal = block.transform.InverseTransformPoint(colliderHit.point);
                if (!m_ignoreBackface || block.transform.InverseTransformPoint(normalizedRay.origin).z <= 0f)
                {
                    if (block.TryLocalQuadPointToOutput(
                            new Vector2(colliderLocal.x, colliderLocal.y),
                            out texturePixelPoint,
                            out normalizedPoint))
                    {
                        return true;
                    }
                }
            }

            var blockTransform = block.transform;
            var localOrigin = blockTransform.InverseTransformPoint(normalizedRay.origin);
            var localDirection = blockTransform.InverseTransformVector(unitWorldDirection);
            if (Mathf.Abs(localDirection.z) <= ParallelPlaneEpsilon)
            {
                return false;
            }

            if (m_ignoreBackface && (localOrigin.z > 0f || localDirection.z < 0f))
            {
                return false;
            }

            // Because unitWorldDirection has unit length in world space and InverseTransformVector is linear,
            // t = -localOrigin.z / localDirection.z is the exact world-space distance along normalizedRay.
            var distance = -localOrigin.z / localDirection.z;
            if (distance < 0f || distance > maxDistance)
            {
                return false;
            }

            var localHit = localOrigin + localDirection * distance;
            return block.TryLocalQuadPointToOutput(
                new Vector2(localHit.x, localHit.y),
                out texturePixelPoint,
                out normalizedPoint);
        }

        private bool TryResolveLinkAtNormalizedPoint(Vector2 normalizedPoint, out string href, out string id)
        {
            href = "";
            id = "";

            var block = WorldSpaceTextBlockComponent();
            if (block == null || !block.isActiveAndEnabled)
            {
                return false;
            }

            var producer = block.EnsureReadyProducer();
            if (producer.TryHitLink(normalizedPoint, out var publishedHit))
            {
                href = publishedHit.Href;
                id = publishedHit.Id;
                return true;
            }

            if (producer.TryGetLinkGeometrySnapshot(out _, out _))
            {
                return false;
            }

            if (!producer.TryGetContentSnapshot(out var content) ||
                !producer.TryGetInlineImageGeometrySnapshot(out var snapshot) ||
                content.ContentVersion != snapshot.ContentVersion)
            {
                return false;
            }

            return TryHitLinkInSnapshot(snapshot, normalizedPoint, out href, out id);
        }

        private static bool TryHitLinkInSnapshot(TextBlockLinkGeometrySnapshot snapshot,
            Vector2 normalizedViewportPoint,
            out string href,
            out string id)
        {
            href = "";
            id = "";
            if (!FloatUtil.IsFinite(normalizedViewportPoint.x) ||
                !FloatUtil.IsFinite(normalizedViewportPoint.y) ||
                normalizedViewportPoint.x < 0f ||
                normalizedViewportPoint.x > 1f ||
                normalizedViewportPoint.y < 0f ||
                normalizedViewportPoint.y > 1f)
            {
                return false;
            }

            var outputPoint = new Vector2(
                normalizedViewportPoint.x * snapshot.VisibleOutputSize.x,
                normalizedViewportPoint.y * snapshot.VisibleOutputSize.y);
            if (!snapshot.ClipRect.Contains(outputPoint))
            {
                return false;
            }

            var fitScale = snapshot.FitScale > 0f && float.IsFinite(snapshot.FitScale) ? snapshot.FitScale : 1f;
            var paragraphPoint = (outputPoint - snapshot.PaintPosition) / fitScale;
            foreach (var annotation in snapshot.Links)
            {
                if (!snapshot.TryGetGeometry(annotation.Occurrence, out var geometry))
                {
                    continue;
                }

                foreach (var blockRange in geometry.BlockRanges)
                {
                    if (blockRange.BlockIndex < 0 || blockRange.BlockIndex >= snapshot.Paragraphs.Count)
                    {
                        continue;
                    }

                    var blockPoint = paragraphPoint - blockRange.FrameOffset;
                    if (snapshot.Paragraphs[blockRange.BlockIndex].HitTestRange(
                            blockRange.StartUtf16,
                            blockRange.EndUtf16,
                            blockPoint))
                    {
                        href = annotation.Href;
                        id = annotation.Id;
                        return true;
                    }
                }
            }

            return false;
        }

        private void InvokeLinkClicked(string href, string id)
        {
            onLinkClicked.Invoke(href);
            onLinkActivated.Invoke(new LinkClickedEventArgs(href, id));
        }

        private WorldSpaceTextBlock? WorldSpaceTextBlockComponent()
        {
            if (worldTextBlockCache == null)
            {
                worldTextBlockCache = GetComponent<WorldSpaceTextBlock>();
            }

            return worldTextBlockCache;
        }
    }
}
