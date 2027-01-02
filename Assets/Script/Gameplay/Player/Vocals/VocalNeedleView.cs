using UnityEngine;
using UnityEngine.Rendering;
using YARG.Core.Chart;
using YARG.Core.Engine.Vocals;
using YARG.Helpers;

namespace YARG.Gameplay.Player
{
    public sealed class VocalNeedleView
    {
        private const float POSITION_LERP = 30f;
        private const float APPEAR_SNAP_MULTIPLIER = 10f;
        private const float ROTATION_LERP = 25f;
        private const float MAX_ROTATION = 12f;
        private const float OUTLINE_WIDTH = 7.5f;
        private const float TALKIE_OUTLINE_WIDTH = 10.5f;
        private const float SINGING_IDLE_OUTLINE_WIDTH = 3.2f;

        private const int TRAIL_CAPACITY = 96;
        private const float MAX_TRAIL_SPAN_X = 3.45f; // ~340px at 1080p
        private const float INITIAL_HIT_SEED_SPAN_X = 0.24f;
        private const float TALKIE_FLARE_SPAN_X = 1.10f;
        private const float MIN_SAMPLE_STEP_X = 0.048f;
        private const float SUSTAIN_DROPOUT_GRACE_SEC = 0.16f;

        private static readonly int OutlineWidthID = Shader.PropertyToID("_OutlineWidth");
        private static readonly int OutlineColorID = Shader.PropertyToID("_OutlineColor");
        private static readonly int BaseColorID = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorID = Shader.PropertyToID("_Color");
        private static Material s_sharedTrailMaterial;

        private readonly Transform _positionRoot;
        private readonly GameObject _visualContainer;
        private readonly MeshRenderer _renderer;
        private readonly Transform _needleTransform;
        private readonly ParticleGroup _particles;
        private readonly ParticleSystem[] _particleSystems;
        private readonly MaterialPropertyBlock _properties = new();
        private readonly Vector3 _initialPosition;
        private readonly Vector3 _duetOffset;
        private readonly Quaternion _initialRotation;

        private readonly Transform _trailSpaceRoot;
        private readonly GameObject _trailRootGo;
        private readonly LineRenderer _outerGlowTrail;
        private readonly LineRenderer _innerCoreTrail;
        private readonly Vector3[] _trailHistory = new Vector3[TRAIL_CAPACITY];
        private readonly Vector3[] _renderBuffer = new Vector3[TRAIL_CAPACITY];
        private readonly Gradient _outerGradient = new();
        private readonly Gradient _innerGradient = new();
        private readonly GradientColorKey[] _outerColorKeys = new GradientColorKey[2];
        private readonly GradientAlphaKey[] _outerAlphaKeys = new GradientAlphaKey[3];
        private readonly GradientColorKey[] _innerColorKeys = new GradientColorKey[2];
        private readonly GradientAlphaKey[] _innerAlphaKeys = new GradientAlphaKey[3];

        private int _trailCount;
        private Color _color;
        private Color _trailAppliedColor = Color.clear;
        private bool _trailAppliedTalkie;
        private float _trailAppliedShimmerBucket = -1f;
        private bool _hasFeedback;
        private float _appliedOutlineWidth = -1f;
        private float _sustainGraceRemaining;
        private bool _isTalkieHitActive;

        public bool IsVisible => _visualContainer != null && _visualContainer.activeSelf;
        public bool HasActiveCometTrail => _trailRootGo != null && _trailRootGo.activeSelf && _trailCount >= 2;
        public bool IsTalkieHitEffectActive => _isTalkieHitActive;
        public int ActiveTrailPointCount => _trailCount;
        public Color CurrentColor => _color;
        public Vector3 CurrentLocalPosition => _positionRoot != null ? _positionRoot.localPosition : Vector3.zero;

        public VocalNeedleView(Transform positionRoot, GameObject visualContainer, MeshRenderer renderer,
            Transform needleTransform, ParticleGroup particles, Color color, Vector3 duetOffset = default)
        {
            _positionRoot = positionRoot;
            _visualContainer = visualContainer;
            _renderer = renderer;
            _needleTransform = needleTransform;
            _particles = particles;
            _particleSystems = particles.GetComponentsInChildren<ParticleSystem>(true);
            _initialPosition = positionRoot.localPosition;
            _duetOffset = duetOffset;
            _initialRotation = needleTransform.localRotation;
            renderer.GetPropertyBlock(_properties);
            _color = color;

            // Parent comet trail sibling under VocalsPlayer so cloning originalRoot for multi-mic never duplicates trails.
            _trailSpaceRoot = positionRoot.parent != null ? positionRoot.parent : positionRoot;
            int layer = renderer.gameObject.layer;

            var particleRenderer = particles != null ? particles.GetComponentInChildren<ParticleSystemRenderer>(true) : null;
            Material highwayTrailMat = (particleRenderer != null && particleRenderer.sharedMaterial != null)
                ? particleRenderer.sharedMaterial
                : GetSharedTrailMaterial();

            _trailRootGo = new GameObject("VocalNeedleCometTrail");
            _trailRootGo.layer = layer;
            _trailRootGo.transform.SetParent(_trailSpaceRoot, false);
            _trailRootGo.transform.localPosition = Vector3.zero;
            _trailRootGo.transform.localRotation = Quaternion.identity;
            _trailRootGo.transform.localScale = Vector3.one;

            _outerGlowTrail = CreateTrailLineRenderer(_trailRootGo.transform, "OuterHalo", layer, highwayTrailMat, headWidth: 0.21f, tailWidth: 0.03f, sortingOrder: -2);
            _innerCoreTrail = CreateTrailLineRenderer(_trailRootGo.transform, "InnerCore", layer, highwayTrailMat, headWidth: 0.095f, tailWidth: 0.016f, sortingOrder: -1);

            ApplyTrailGradient(color, isTalkie: false, shimmer: 0f, force: true);
            Reset();
        }

        private static Material GetSharedTrailMaterial()
        {
            if (s_sharedTrailMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
                if (shader != null)
                {
                    s_sharedTrailMaterial = new Material(shader)
                    {
                        name = "VocalCometTrailSharedMat",
                        hideFlags = HideFlags.HideAndDontSave,
                    };
                }
            }
            return s_sharedTrailMaterial;
        }

        private static LineRenderer CreateTrailLineRenderer(
            Transform parent,
            string name,
            int layer,
            Material trailMaterial,
            float headWidth,
            float tailWidth,
            int sortingOrder)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            // Rotate +90 deg on X so transform.forward == (0, -1, 0), matching VocalTrack's top-down orthographic camera
            // so LineAlignment.TransformZ extrudes ribbon width flat in the (X, Z) vocal highway plane.
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.alignment = LineAlignment.TransformZ;
            lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            lr.allowOcclusionWhenDynamic = false;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 3;
            lr.sortingOrder = sortingOrder;
            lr.sharedMaterial = trailMaterial != null ? trailMaterial : GetSharedTrailMaterial();

            var widthCurve = new AnimationCurve(
                new Keyframe(0f, headWidth),
                new Keyframe(0.45f, Mathf.Lerp(headWidth, tailWidth, 0.48f)),
                new Keyframe(1f, tailWidth));
            lr.widthCurve = widthCurve;
            lr.positionCount = 0;
            return lr;
        }

        public void Update(VocalNote target, float pitch, bool singing, bool hitting, Color color,
            GameManager gameManager, VocalsEngineParameters parameters, bool hide)
        {
            if (!singing || hide)
            {
                Stop(preserveSustainGrace: !hide && gameManager != null && !gameManager.Rewinding);
                return;
            }

            float positionRate = POSITION_LERP;
            bool justAppeared = !_visualContainer.activeSelf;
            if (justAppeared)
            {
                _visualContainer.SetActive(true);
                positionRate *= APPEAR_SNAP_MULTIPLIER;
            }

            float targetPitch = target?.PitchAtSongTime(gameManager.VisualTime) ?? -1f;
            float rotation = 0f;
            bool onNote = target != null && hitting && !gameManager.Rewinding;
            bool isTalkieHit = onNote && target.IsNonPitched;
            _isTalkieHitActive = isTalkieHit;

            float talkieShimmer = isTalkieHit ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 28f)) : 0f;
            SetFeedback(onNote, singingActive: !gameManager.Rewinding, color, isTalkieHit, talkieShimmer);

            if (onNote)
            {
                if (!target.IsNonPitched)
                {
                    var (distance, _) = PitchDistance(targetPitch, pitch);
                    float deadZone = parameters.PitchWindowPerfect / 2;
                    float adjusted = distance >= 0 ? Mathf.Max(0, distance - deadZone) : Mathf.Min(0, distance + deadZone);
                    float window = parameters.PitchWindow - deadZone;
                    rotation = window > 0 ? Mathf.Clamp(adjusted / window, -1, 1) * MAX_ROTATION : 0;
                    pitch = targetPitch;
                }
            }
            else if (target != null && !target.IsNonPitched)
            {
                var (_, octaveShift) = PitchDistance(targetPitch, pitch);
                pitch = pitch % 12f + 12f * ((int) (targetPitch / 12f) + octaveShift);
            }
            else
            {
                pitch += 12f;
            }

            var position = _positionRoot.localPosition;
            position.x = _initialPosition.x + _duetOffset.x;
            position.y = _initialPosition.y + _duetOffset.y;
            float desiredZ;
            if (isTalkieHit)
            {
                // Keep unpitched talkie hits centered smoothly in the staff with subtle shimmer oscillation
                // instead of jumping +12 semitones to the top ceiling.
                desiredZ = gameManager.VocalTrack.GetTrackMidpointZ() + (Mathf.Sin(Time.unscaledTime * 24f) * 0.035f);
            }
            else if (onNote && target != null)
            {
                desiredZ = gameManager.VocalTrack.GetRenderedNoteZ(target, gameManager.VisualTime, pitch);
            }
            else
            {
                desiredZ = gameManager.VocalTrack.GetPosForPitch(pitch);
            }

            position.z = justAppeared
                ? desiredZ
                : Mathf.Lerp(position.z, desiredZ, Time.deltaTime * positionRate);
            _positionRoot.localPosition = position;

            float scalePulse = isTalkieHit ? (1.08f + 0.14f * talkieShimmer) : 1.0f;
            _needleTransform.localScale = Vector3.one * scalePulse;
            _needleTransform.rotation = Quaternion.Lerp(_needleTransform.rotation,
                Quaternion.Euler(0, rotation + 90f, 0), Time.deltaTime * ROTATION_LERP);

            UpdateCometTrail(position, color, onNote, isTalkieHit, talkieShimmer, gameManager.VocalTrack.TrackSpeed);
        }

        private void UpdateCometTrail(Vector3 headPos, Color color, bool hitting, bool isTalkieHit, float talkieShimmer, float trackSpeed)
        {
            if (_trailRootGo == null)
            {
                return;
            }

            float dt = Mathf.Max(0f, Time.deltaTime);
            float scrollStep = Mathf.Max(0.01f, trackSpeed) * dt;
            Vector3 trailHead = new(headPos.x - 0.04f, headPos.y - 0.015f, headPos.z);

            if (!hitting)
            {
                // Brief sustain dropout hysteresis prevents consonant dips from resetting the trail mid-sustain,
                // while genuinely off-note / off-pitch singing hides the comet trail completely.
                if (_sustainGraceRemaining > 0f && _trailCount >= 2)
                {
                    _sustainGraceRemaining -= dt;
                    if (_sustainGraceRemaining > 0f)
                    {
                        AdvanceExistingTrailPoints(trailHead, scrollStep, MAX_TRAIL_SPAN_X, appendHead: false);
                        RenderTrailPoints();
                        return;
                    }
                }

                _sustainGraceRemaining = 0f;
                ClearTrail();
                return;
            }

            _sustainGraceRemaining = SUSTAIN_DROPOUT_GRACE_SEC;

            if (!_trailRootGo.activeSelf)
            {
                _trailRootGo.SetActive(true);
            }

            ApplyTrailGradient(color, isTalkieHit, talkieShimmer, force: false);
            float maxSpan = isTalkieHit ? TALKIE_FLARE_SPAN_X : MAX_TRAIL_SPAN_X;

            if (_trailCount < 2)
            {
                // Seed a compact 4-point wake at note-hit onset so sustains grow organically
                // without a 1.45-unit pre-bar snapping when ring buffer reaches capacity.
                float seedSpan = isTalkieHit ? 0.55f : INITIAL_HIT_SEED_SPAN_X;
                const int seedPoints = 4;
                _trailCount = seedPoints;
                for (int i = 0; i < seedPoints; i++)
                {
                    float t = i / (float) (seedPoints - 1);
                    _trailHistory[i] = new Vector3(trailHead.x - (t * seedSpan), trailHead.y, trailHead.z);
                }
            }
            else
            {
                AdvanceExistingTrailPoints(trailHead, scrollStep, maxSpan, appendHead: true);
            }

            if (_trailCount < 2)
            {
                _trailHistory[0] = trailHead;
                _trailHistory[1] = new Vector3(trailHead.x - 0.20f, trailHead.y, trailHead.z);
                _trailCount = 2;
            }

            RenderTrailPoints();
        }

        private void AdvanceExistingTrailPoints(Vector3 trailHead, float scrollStep, float maxSpanX, bool appendHead)
        {
            int validCount = 0;
            for (int i = 0; i < _trailCount; i++)
            {
                Vector3 pt = _trailHistory[i];
                pt.x -= scrollStep;
                if (trailHead.x - pt.x <= maxSpanX)
                {
                    _trailHistory[validCount++] = pt;
                }
            }
            _trailCount = validCount;

            if (!appendHead)
            {
                return;
            }

            if (_trailCount == 0)
            {
                _trailHistory[0] = trailHead;
                _trailCount = 1;
            }
            else if (trailHead.x - _trailHistory[0].x >= MIN_SAMPLE_STEP_X)
            {
                int newCount = Mathf.Min(TRAIL_CAPACITY, _trailCount + 1);
                for (int i = newCount - 1; i >= 1; i--)
                {
                    _trailHistory[i] = _trailHistory[i - 1];
                }
                _trailHistory[0] = trailHead;
                _trailCount = newCount;
            }
            else
            {
                _trailHistory[0] = trailHead;
            }
        }

        private void RenderTrailPoints()
        {
            if (_trailCount < 2)
            {
                ClearTrail();
                return;
            }

            for (int i = 0; i < _trailCount; i++)
            {
                _renderBuffer[i] = _trailSpaceRoot != null
                    ? _trailSpaceRoot.TransformPoint(_trailHistory[i])
                    : _trailHistory[i];
            }

            _outerGlowTrail.positionCount = _trailCount;
            _outerGlowTrail.SetPositions(_renderBuffer);
            _innerCoreTrail.positionCount = _trailCount;
            _innerCoreTrail.SetPositions(_renderBuffer);
        }

        private void ApplyTrailGradient(Color color, bool isTalkie, float shimmer, bool force)
        {
            float bucket = isTalkie ? Mathf.Round(shimmer * 8f) : 0f;
            if (!force && _trailAppliedColor == color && _trailAppliedTalkie == isTalkie && Mathf.Approximately(_trailAppliedShimmerBucket, bucket))
            {
                return;
            }

            _trailAppliedColor = color;
            _trailAppliedTalkie = isTalkie;
            _trailAppliedShimmerBucket = bucket;

            Color brightCore = isTalkie
                ? Color.Lerp(color, Color.white, 0.68f + (0.24f * shimmer))
                : Color.Lerp(color, Color.white, 0.50f);
            Color outerTint = isTalkie
                ? Color.Lerp(color, Color.white, 0.25f * shimmer)
                : color;
            float outerAlpha = isTalkie ? (0.58f + 0.22f * shimmer) : 0.48f;
            float innerAlpha = 0.96f;

            _outerColorKeys[0] = new GradientColorKey(outerTint, 0f);
            _outerColorKeys[1] = new GradientColorKey(color, 1f);
            _outerAlphaKeys[0] = new GradientAlphaKey(outerAlpha, 0f);
            _outerAlphaKeys[1] = new GradientAlphaKey(outerAlpha * 0.45f, 0.55f);
            _outerAlphaKeys[2] = new GradientAlphaKey(0f, 1f);
            _outerGradient.SetKeys(_outerColorKeys, _outerAlphaKeys);

            _innerColorKeys[0] = new GradientColorKey(brightCore, 0f);
            _innerColorKeys[1] = new GradientColorKey(color, 1f);
            _innerAlphaKeys[0] = new GradientAlphaKey(innerAlpha, 0f);
            _innerAlphaKeys[1] = new GradientAlphaKey(innerAlpha * 0.52f, 0.52f);
            _innerAlphaKeys[2] = new GradientAlphaKey(0f, 1f);
            _innerGradient.SetKeys(_innerColorKeys, _innerAlphaKeys);

            if (_outerGlowTrail != null)
            {
                _outerGlowTrail.colorGradient = _outerGradient;
            }
            if (_innerCoreTrail != null)
            {
                _innerCoreTrail.colorGradient = _innerGradient;
            }
        }

        private void SetFeedback(bool hittingNote, bool singingActive, Color color, bool isTalkieHit, float talkieShimmer)
        {
            if (hittingNote) _particles.Play();
            else _particles.Stop();

            float desiredWidth = isTalkieHit
                ? (TALKIE_OUTLINE_WIDTH + 2.8f * talkieShimmer)
                : (hittingNote ? OUTLINE_WIDTH : (singingActive ? SINGING_IDLE_OUTLINE_WIDTH : 0f));

            Color outlineColor = isTalkieHit
                ? Color.Lerp(color, Color.white, 0.45f + 0.35f * talkieShimmer)
                : color;

            if (_hasFeedback && !isTalkieHit && _color == color && Mathf.Approximately(_appliedOutlineWidth, desiredWidth))
            {
                return;
            }

            _properties.SetFloat(OutlineWidthID, desiredWidth);
            _properties.SetColor(OutlineColorID, outlineColor);
            _properties.SetColor(BaseColorID, Color.Lerp(Color.white, color, 0.55f));
            _properties.SetColor(LegacyColorID, Color.Lerp(Color.white, color, 0.55f));
            _renderer.SetPropertyBlock(_properties);

            Color particleColor = isTalkieHit ? Color.Lerp(color, Color.white, 0.50f) : color;
            foreach (var system in _particleSystems)
            {
                var main = system.main;
                main.startColor = particleColor;
            }
            _color = color;
            _hasFeedback = true;
            _appliedOutlineWidth = desiredWidth;
        }

        public void Stop(bool preserveSustainGrace = false)
        {
            _isTalkieHitActive = false;
            SetFeedback(hittingNote: false, singingActive: false, _color, isTalkieHit: false, talkieShimmer: 0f);
            _visualContainer.SetActive(false);
            _needleTransform.localScale = Vector3.one;

            if (preserveSustainGrace && _sustainGraceRemaining > 0f && _trailCount >= 2)
            {
                _sustainGraceRemaining -= Mathf.Max(0f, Time.deltaTime);
                if (_sustainGraceRemaining > 0f)
                {
                    if (_trailRootGo != null && _trailRootGo.activeSelf)
                    {
                        _trailRootGo.SetActive(false);
                    }
                    return;
                }
            }

            _sustainGraceRemaining = 0f;
            ClearTrail();
        }

        public void Reset()
        {
            _sustainGraceRemaining = 0f;
            _isTalkieHitActive = false;
            Stop(preserveSustainGrace: false);
            foreach (var system in _particleSystems) system.Clear();
            _positionRoot.localPosition = _initialPosition + _duetOffset;
            _needleTransform.localRotation = _initialRotation;
            _needleTransform.localScale = Vector3.one;
        }

        private void ClearTrail()
        {
            _trailCount = 0;
            if (_outerGlowTrail != null) _outerGlowTrail.positionCount = 0;
            if (_innerCoreTrail != null) _innerCoreTrail.positionCount = 0;
            if (_trailRootGo != null && _trailRootGo.activeSelf)
            {
                _trailRootGo.SetActive(false);
            }
        }

        private static (float Distance, int OctaveShift) PitchDistance(float target, float other)
        {
            target %= 12f;
            other %= 12f;
            float closest = other - target;
            int octaveShift = 0;
            float upper = other + 12f - target;
            if (Mathf.Abs(upper) < Mathf.Abs(closest))
            {
                closest = upper;
                octaveShift = 1;
            }
            float lower = other - 12f - target;
            if (Mathf.Abs(lower) < Mathf.Abs(closest))
            {
                closest = lower;
                octaveShift = -1;
            }
            return (closest, octaveShift);
        }
    }
}
