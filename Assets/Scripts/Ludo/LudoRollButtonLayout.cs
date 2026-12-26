using UnityEngine;

namespace LudoEmpire.Ludo
{
    /// <summary>
    /// Keeps the Roll Dice button off the board. Portrait keeps the layout saved in the scene; landscape
    /// docks the button bottom-right, beside the board's on-screen outline. Only position and size change.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class LudoRollButtonLayout : MonoBehaviour
    {
        [SerializeField] private Transform boardRoot;

        private const float RightEdge = 0.98f, TightRightEdge = 0.997f, Bottom = 0.04f, Height = 0.2f, MaxWidth = 0.17f, MinWidth = 0.08f, Gap = 0.015f;

        private RectTransform _rect;
        private Vector2 _anchorMin, _anchorMax, _pivot, _position, _size;
        private Renderer[] _board;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            _anchorMin = _rect.anchorMin;
            _anchorMax = _rect.anchorMax;
            _pivot = _rect.pivot;
            _position = _rect.anchoredPosition;
            _size = _rect.sizeDelta;
            _board = boardRoot != null ? boardRoot.GetComponentsInChildren<Renderer>() : new Renderer[0];
        }

        // every frame: the screen can rotate and the player can orbit or zoom the camera
        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (cam.pixelWidth <= cam.pixelHeight)
            {
                Apply(_anchorMin, _anchorMax, _pivot, _position, _size);
                return;
            }

            float free = BoardRight(cam) + Gap;
            // squarish screens (tablets) have a thin margin, so use it up to the screen edge
            float right = free + MinWidth > RightEdge ? TightRightEdge : RightEdge;
            float left = Mathf.Clamp(free, right - MaxWidth, right - MinWidth);
            Apply(new Vector2(left, Bottom), new Vector2(right, Bottom + Height), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
        }

        private float BoardRight(Camera cam)
        {
            float right = 0f;
            foreach (var part in _board)
            {
                Bounds b = part.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z);
                    right = Mathf.Max(right, cam.WorldToViewportPoint(corner).x);
                }
            }
            return right;
        }

        private void Apply(Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
        {
            if (_rect.anchorMin == anchorMin && _rect.anchorMax == anchorMax && _rect.sizeDelta == size &&
                _rect.anchoredPosition == position) return;
            _rect.anchorMin = anchorMin;
            _rect.anchorMax = anchorMax;
            _rect.pivot = pivot;
            _rect.anchoredPosition = position;
            _rect.sizeDelta = size;
        }
    }
}
