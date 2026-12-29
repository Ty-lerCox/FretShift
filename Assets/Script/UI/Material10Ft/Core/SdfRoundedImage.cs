#nullable enable
using UnityEngine;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    public enum ConnectedSegment
    {
        Single,
        Left,
        Middle,
        Right,
    }

    /// <summary>
    /// Shared material &amp; vertex-packing helpers for <see cref="SdfRoundedImage"/> and <see cref="SdfRoundedRawImage"/>.
    /// Uses a single shared <c>UI/FretShiftRoundedRectSDF</c> material so all uGUI cards, pills, connected button
    /// groups, circular 5-fret badges, borders, and drop shadows batch cleanly with zero per-widget Material clones.
    /// </summary>
    internal static class FretShiftSdfMaterialCache
    {
        private const AdditionalCanvasShaderChannels REQUIRED_CHANNELS =
            AdditionalCanvasShaderChannels.TexCoord1 |
            AdditionalCanvasShaderChannels.TexCoord2 |
            AdditionalCanvasShaderChannels.TexCoord3;

        private static Material? _sharedMaterial;

        public static Material GetSharedMaterial(Material fallback)
        {
            if (_sharedMaterial != null)
            {
                return _sharedMaterial;
            }

            Shader? shader = Resources.Load<Shader>("Shaders/FretShiftSdfUi");
            if (shader == null)
            {
                shader = Shader.Find("UI/FretShiftRoundedRectSDF");
            }

            if (shader != null && shader.isSupported)
            {
                _sharedMaterial = new Material(shader)
                {
                    name = "FretShiftSdfUi_SharedMat",
                    hideFlags = HideFlags.DontSave,
                };
                return _sharedMaterial;
            }

            return fallback;
        }

        public static void EnsureCanvasChannels(Canvas? canvas)
        {
            if (canvas == null)
            {
                return;
            }

            Canvas root = canvas.rootCanvas != null ? canvas.rootCanvas : canvas;
            if ((root.additionalShaderChannels & REQUIRED_CHANNELS) != REQUIRED_CHANNELS)
            {
                root.additionalShaderChannels |= REQUIRED_CHANNELS;
            }
        }

        public static float PackPair12(int hi12, int lo12)
        {
            int h = Mathf.Clamp(hi12, 0, 4095);
            int l = Mathf.Clamp(lo12, 0, 4095);
            return h * 4096f + l;
        }

        public static Vector2 PackColor32(Color c)
        {
            Color32 c32 = c;
            float rg = c32.r * 256f + c32.g;
            float ba = c32.b * 256f + c32.a;
            return new Vector2(rg, ba);
        }

        public static void PopulateSdfQuad(
            VertexHelper vh,
            Rect rect,
            Rect uvRect,
            Vector4 cornerRadiiTlTrBrBl,
            bool isPill,
            Color fill1,
            Color fill2,
            bool horizontalGradient,
            float borderThickness,
            Color borderColor,
            float shadowSoftness,
            float shadowOffsetY,
            float shadowAlpha,
            bool shadowIsGoldGlow,
            bool enableDither)
        {
            vh.Clear();

            float halfW = Mathf.Max(0.5f, rect.width * 0.5f);
            float halfH = Mathf.Max(0.5f, rect.height * 0.5f);
            Vector2 center = rect.center;

            float maxR = Mathf.Min(halfW, halfH);
            float rTL, rTR, rBR, rBL;
            if (isPill)
            {
                rTL = rTR = rBR = rBL = maxR;
            }
            else
            {
                rTL = Mathf.Clamp(cornerRadiiTlTrBrBl.x, 0f, maxR);
                rTR = Mathf.Clamp(cornerRadiiTlTrBrBl.y, 0f, maxR);
                rBR = Mathf.Clamp(cornerRadiiTlTrBrBl.z, 0f, maxR);
                rBL = Mathf.Clamp(cornerRadiiTlTrBrBl.w, 0f, maxR);
            }

            bool hasShadow = shadowSoftness > 0.25f && shadowAlpha > 0.002f;
            float padX = hasShadow ? (shadowSoftness * 1.35f + 2f) : 1.25f;
            float padY = hasShadow ? (shadowSoftness * 1.35f + Mathf.Abs(shadowOffsetY) + 2f) : 1.25f;

            float extW = halfW + padX;
            float extH = halfH + padY;

            // Pack constant SDF parameters into uv1, uv2, uv3
            float packedTrBr = PackPair12(Mathf.RoundToInt(rTR * 4f), Mathf.RoundToInt(rBR * 4f));
            float packedTlBl = PackPair12(Mathf.RoundToInt(rTL * 4f), Mathf.RoundToInt(rBL * 4f));
            Vector4 uv1 = new(halfW, halfH, packedTrBr, packedTlBl);

            Vector2 f1 = PackColor32(fill1);
            Vector2 f2 = PackColor32(fill2);
            Vector4 uv2 = new(f1.x, f1.y, f2.x, f2.y);

            Vector2 bc = PackColor32(borderColor);
            int btQuant = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0f, borderThickness) * 8f), 0, 4095);
            int ssQuant = hasShadow ? Mathf.Clamp(Mathf.RoundToInt(shadowSoftness * 4f), 0, 4095) : 0;
            float packedBorderShadow = PackPair12(btQuant, ssQuant);

            int offQuant = Mathf.Clamp(Mathf.RoundToInt((Mathf.Clamp(shadowOffsetY, -128f, 127.75f) + 128f) * 4f), 0, 1023);
            int hiFlags = offQuant | (shadowIsGoldGlow ? 1024 : 0) | (horizontalGradient ? 2048 : 0);
            int saQuant = hasShadow ? Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(shadowAlpha) * 255f), 0, 255) : 0;
            int loFlags = saQuant | (enableDither ? 256 : 0);
            float packedFlags = PackPair12(hiFlags, loFlags);

            Vector4 uv3 = new(bc.x, bc.y, packedBorderShadow, packedFlags);

            // Map texture UVs linearly across [-halfW..+halfW, -halfH..+halfH], clamped in shadow pad region
            float uLeft = uvRect.xMin - (padX / Mathf.Max(1f, rect.width)) * uvRect.width;
            float uRight = uvRect.xMax + (padX / Mathf.Max(1f, rect.width)) * uvRect.width;
            float vBottom = uvRect.yMin - (padY / Mathf.Max(1f, rect.height)) * uvRect.height;
            float vTop = uvRect.yMax + (padY / Mathf.Max(1f, rect.height)) * uvRect.height;

            Color32 white = new(255, 255, 255, 255);
            Vector3 normal = Vector3.back;
            Vector4 tangent = new(1f, 0f, 0f, -1f);

            vh.AddVert(new Vector3(center.x - extW, center.y - extH, 0f), white, new Vector4(-extW, -extH, uLeft, vBottom), uv1, uv2, uv3, normal, tangent);
            vh.AddVert(new Vector3(center.x - extW, center.y + extH, 0f), white, new Vector4(-extW, extH, uLeft, vTop), uv1, uv2, uv3, normal, tangent);
            vh.AddVert(new Vector3(center.x + extW, center.y + extH, 0f), white, new Vector4(extW, extH, uRight, vTop), uv1, uv2, uv3, normal, tangent);
            vh.AddVert(new Vector3(center.x + extW, center.y - extH, 0f), white, new Vector4(extW, -extH, uRight, vBottom), uv1, uv2, uv3, normal, tangent);

            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }
    }

    /// <summary>
    /// Mathematical GPU SDF replacement for legacy 9-sliced <see cref="Image"/> panels, pills, buttons, and borders.
    /// Inherits directly from <see cref="Image"/> so all existing <c>GetComponent&lt;Image&gt;()</c> and <c>img.color</c>
    /// mutations across FretShift work transparently while rendering with sub-pixel 4K anti-aliasing.
    /// </summary>
    public sealed class SdfRoundedImage : Image
    {
        // (TopLeft, TopRight, BottomRight, BottomLeft)
        private Vector4 _cornerRadii = new(24f, 24f, 24f, 24f);
        private bool _isPill;
        private bool _useGradient;
        private Color _gradientColor = Color.white;
        private bool _horizontalGradient;
        private float _borderThickness;
        private Color _borderColor = Color.clear;
        private float _shadowSoftness;
        private float _shadowOffsetY = -10f;
        private float _shadowAlpha;
        private bool _shadowIsGoldGlow;
        private bool _enableDither = true;

        public Vector4 CornerRadii
        {
            get => _cornerRadii;
            set
            {
                if (_cornerRadii != value || _isPill)
                {
                    _cornerRadii = value;
                    _isPill = false;
                    SetVerticesDirty();
                }
            }
        }

        public bool IsPill
        {
            get => _isPill;
            set
            {
                if (_isPill != value)
                {
                    _isPill = value;
                    SetVerticesDirty();
                }
            }
        }

        public bool UseGradient
        {
            get => _useGradient;
            set
            {
                if (_useGradient != value)
                {
                    _useGradient = value;
                    SetVerticesDirty();
                }
            }
        }

        public Color GradientColor
        {
            get => _gradientColor;
            set
            {
                if (_gradientColor != value)
                {
                    _gradientColor = value;
                    SetVerticesDirty();
                }
            }
        }

        public bool HorizontalGradient
        {
            get => _horizontalGradient;
            set
            {
                if (_horizontalGradient != value)
                {
                    _horizontalGradient = value;
                    SetVerticesDirty();
                }
            }
        }

        public float BorderThickness
        {
            get => _borderThickness;
            set
            {
                if (!Mathf.Approximately(_borderThickness, value))
                {
                    _borderThickness = Mathf.Max(0f, value);
                    SetVerticesDirty();
                }
            }
        }

        public Color BorderColor
        {
            get => _borderColor;
            set
            {
                if (_borderColor != value)
                {
                    _borderColor = value;
                    SetVerticesDirty();
                }
            }
        }

        public float ShadowSoftness
        {
            get => _shadowSoftness;
            set
            {
                if (!Mathf.Approximately(_shadowSoftness, value))
                {
                    _shadowSoftness = Mathf.Max(0f, value);
                    SetVerticesDirty();
                }
            }
        }

        public float ShadowOffsetY
        {
            get => _shadowOffsetY;
            set
            {
                if (!Mathf.Approximately(_shadowOffsetY, value))
                {
                    _shadowOffsetY = value;
                    SetVerticesDirty();
                }
            }
        }

        public float ShadowAlpha
        {
            get => _shadowAlpha;
            set
            {
                if (!Mathf.Approximately(_shadowAlpha, value))
                {
                    _shadowAlpha = Mathf.Clamp01(value);
                    SetVerticesDirty();
                }
            }
        }

        public bool ShadowIsGoldGlow
        {
            get => _shadowIsGoldGlow;
            set
            {
                if (_shadowIsGoldGlow != value)
                {
                    _shadowIsGoldGlow = value;
                    SetVerticesDirty();
                }
            }
        }

        public bool EnableDither
        {
            get => _enableDither;
            set
            {
                if (_enableDither != value)
                {
                    _enableDither = value;
                    SetVerticesDirty();
                }
            }
        }

        public override Material defaultMaterial => FretShiftSdfMaterialCache.GetSharedMaterial(base.defaultMaterial);

        public void SetUniformRadius(float radius)
        {
            _isPill = radius >= 999f;
            _cornerRadii = new Vector4(radius, radius, radius, radius);
            SetVerticesDirty();
        }

        public void SetConnectedSegmentRadius(ConnectedSegment segment, float innerRadius = 8f, float outerPillRadius = 9999f)
        {
            _isPill = false;
            _cornerRadii = segment switch
            {
                ConnectedSegment.Left => new Vector4(outerPillRadius, innerRadius, innerRadius, outerPillRadius),
                ConnectedSegment.Middle => new Vector4(innerRadius, innerRadius, innerRadius, innerRadius),
                ConnectedSegment.Right => new Vector4(innerRadius, outerPillRadius, outerPillRadius, innerRadius),
                _ => new Vector4(outerPillRadius, outerPillRadius, outerPillRadius, outerPillRadius),
            };
            if (segment == ConnectedSegment.Single && outerPillRadius >= 999f)
            {
                _isPill = true;
            }
            SetVerticesDirty();
        }

        public void SetBorder(float thickness, Color borderColor)
        {
            _borderThickness = Mathf.Max(0f, thickness);
            _borderColor = borderColor;
            SetVerticesDirty();
        }

        public void SetGradient(Color startColor, Color endColor, bool horizontal = false)
        {
            color = startColor;
            _gradientColor = endColor;
            _useGradient = true;
            _horizontalGradient = horizontal;
            SetVerticesDirty();
        }

        public void ClearGradient()
        {
            if (_useGradient)
            {
                _useGradient = false;
                SetVerticesDirty();
            }
        }

        public void SetElevationShadow(float softness, float offsetY, float alpha, bool goldGlow = false)
        {
            _shadowSoftness = Mathf.Max(0f, softness);
            _shadowOffsetY = offsetY;
            _shadowAlpha = Mathf.Clamp01(alpha);
            _shadowIsGoldGlow = goldGlow;
            SetVerticesDirty();
        }

        public void ClearShadow()
        {
            if (_shadowAlpha > 0f || _shadowSoftness > 0f)
            {
                _shadowAlpha = 0f;
                _shadowSoftness = 0f;
                _shadowIsGoldGlow = false;
                SetVerticesDirty();
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            FretShiftSdfMaterialCache.EnsureCanvasChannels(canvas);
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            FretShiftSdfMaterialCache.EnsureCanvasChannels(canvas);
        }

        protected override void OnPopulateMesh(VertexHelper toFill)
        {
            // If an explicit Sliced/Tiled/Filled sprite was assigned by legacy code, fall back to Image mesh
            if (overrideSprite != null && type != Type.Simple)
            {
                base.OnPopulateMesh(toFill);
                return;
            }

            FretShiftSdfMaterialCache.EnsureCanvasChannels(canvas);

            Rect r = GetPixelAdjustedRect();
            Rect uv = new(0f, 0f, 1f, 1f);
            if (overrideSprite != null)
            {
                Vector4 outer = UnityEngine.Sprites.DataUtility.GetOuterUV(overrideSprite);
                uv = Rect.MinMaxRect(outer.x, outer.y, outer.z, outer.w);
            }

            Color c1 = color;
            Color c2 = _useGradient ? _gradientColor : c1;

            FretShiftSdfMaterialCache.PopulateSdfQuad(
                toFill,
                r,
                uv,
                _cornerRadii,
                _isPill,
                c1,
                c2,
                _horizontalGradient,
                _borderThickness,
                _borderColor,
                _shadowSoftness,
                _shadowOffsetY,
                _shadowAlpha,
                _shadowIsGoldGlow,
                _enableDither);
        }
    }

    /// <summary>
    /// High-DPI SDF rounded-corner <see cref="RawImage"/> for album covers, concert stage photography,
    /// venue cards, and 3D instrument showroom renders. Eliminates square-corner <see cref="RectMask2D"/> leaks
    /// and stencil aliasing while remaining 100% compatible with <c>rawImage.LoadAlbumCover(...)</c>.
    /// </summary>
    public sealed class SdfRoundedRawImage : RawImage
    {
        private Vector4 _cornerRadii = new(20f, 20f, 20f, 20f);
        private bool _isPill;
        private float _borderThickness;
        private Color _borderColor = Color.clear;
        private float _shadowSoftness;
        private float _shadowOffsetY = -10f;
        private float _shadowAlpha;

        public Vector4 CornerRadii
        {
            get => _cornerRadii;
            set
            {
                if (_cornerRadii != value)
                {
                    _cornerRadii = value;
                    SetVerticesDirty();
                }
            }
        }

        public bool IsPill
        {
            get => _isPill;
            set
            {
                if (_isPill != value)
                {
                    _isPill = value;
                    SetVerticesDirty();
                }
            }
        }

        public override Material defaultMaterial => FretShiftSdfMaterialCache.GetSharedMaterial(base.defaultMaterial);

        public void SetUniformRadius(float radius)
        {
            _isPill = radius >= 999f;
            _cornerRadii = new Vector4(radius, radius, radius, radius);
            SetVerticesDirty();
        }

        public void SetBorder(float thickness, Color borderColor)
        {
            _borderThickness = Mathf.Max(0f, thickness);
            _borderColor = borderColor;
            SetVerticesDirty();
        }

        public void SetElevationShadow(float softness, float offsetY, float alpha)
        {
            _shadowSoftness = Mathf.Max(0f, softness);
            _shadowOffsetY = offsetY;
            _shadowAlpha = Mathf.Clamp01(alpha);
            SetVerticesDirty();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            FretShiftSdfMaterialCache.EnsureCanvasChannels(canvas);
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            FretShiftSdfMaterialCache.EnsureCanvasChannels(canvas);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            FretShiftSdfMaterialCache.EnsureCanvasChannels(canvas);

            Rect r = GetPixelAdjustedRect();
            Color c = color;

            FretShiftSdfMaterialCache.PopulateSdfQuad(
                vh,
                r,
                uvRect,
                _cornerRadii,
                _isPill,
                c,
                c,
                horizontalGradient: false,
                _borderThickness,
                _borderColor,
                _shadowSoftness,
                _shadowOffsetY,
                _shadowAlpha,
                shadowIsGoldGlow: false,
                enableDither: false);
        }
    }
}
