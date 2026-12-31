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
        private const float SINGING_IDLE_OUTLINE_WIDTH = 3.2f;

        private const int TRAIL_CAPACITY = 44;
        private const float MAX_TRAIL_SPAN_X = 3.45f; // ~340px at 1080p
        private const float INITIAL_SEED_SPAN_X = 1.45f;
        private const float MIN_SAMPLE_STEP_X = 0.055f;

        private static readonly int OutlineWidthID = Shader.PropertyToID("_OutlineWidth");
        private static readonly int OutlineColorID = Shader.PropertyToID("_OutlineColor");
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
        private bool _trailAppliedHitting;
        private bool _hasFeedback;
        private float _appliedOutlineWidth = -1f;

        public bool IsVisible => _visualContainer != null && _visualContainer.activeSelf;
        public bool HasActiveCometTrail => _trailRootGo != null && _trailRootGo.activeSelf && _trailCount >= 2;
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

            ApplyTrailGradient(color, hitting: false, force: true);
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
                Stop();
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
            bool onNote = target != null && hitting;
            SetFeedback(onNote && !gameManager.Rewinding, singingActive: !gameManager.Rewinding, color);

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
                else
                {
                    pitch += 12f;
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
            float desiredZ = (onNote && target != null && !target.IsNonPitched)
                ? gameManager.VocalTrack.GetRenderedNoteZ(target, gameManager.VisualTime, pitch)
                : gameManager.VocalTrack.GetPosForPitch(pitch);
            position.z = justAppeared
                ? desiredZ
                : Mathf.Lerp(position.z, desiredZ, Time.deltaTime * positionRate);
            _positionRoot.localPosition = position;
            _needleTransform.rotation = Quaternion.Lerp(_needleTransform.rotation,
                Quaternion.Euler(0, rotation + 90f, 0), Time.deltaTime * ROTATION_LERP);

            UpdateCometTrail(position, color, onNote && !gameManager.Rewinding, gameManager.VocalTrack.TrackSpeed, justAppeared);
        }

        private void UpdateCometTrail(Vector3 headPos, Color color, bool hitting, float trackSpeed, bool justAppeared)
        {
            if (_trailRootGo == null)
            {
                return;
            }

            if (!_trailRootGo.activeSelf)
            {
                _trailRootGo.SetActive(true);
            }

            ApplyTrailGradient(color, hitting, force: false);

            Vector3 trailHead = new(headPos.x - 0.04f, headPos.y - 0.015f, headPos.z);
            float scrollStep = Mathf.Max(0.01f, trackSpeed) * Mathf.Max(0f, Time.deltaTime);

            if (justAppeared || _trailCount == 0)
            {
                // Seed a smooth immediate luminous comet wake behind the needle head so single-burst phrases
                // and instant visual captures immediately show the signature comet tail.
                const int seedPoints = 10;
                _trailCount = seedPoints;
                for (int i = 0; i < seedPoints; i++)
                {
                    float t = i / (float) (seedPoints - 1);
                    _trailHistory[i] = new Vector3(trailHead.x - (t * INITIAL_SEED_SPAN_X), trailHead.y, trailHead.z);
                }
            }
            else
            {
                // Shift historical pitch points left along the scrolling vocal ribbon
                int validCount = 0;
                for (int i = 0; i < _trailCount; i++)
                {
                    Vector3 pt = _trailHistory[i];
                    pt.x -= scrollStep;
                    if (trailHead.x - pt.x <= MAX_TRAIL_SPAN_X)
                    {
                        _trailHistory[validCount++] = pt;
                    }
                }
                _trailCount = validCount;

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

            if (_trailCount < 2)
            {
                _trailHistory[0] = trailHead;
                _trailHistory[1] = new Vector3(trailHead.x - 0.65f, trailHead.y, trailHead.z);
                _trailCount = 2;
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

        private void ApplyTrailGradient(Color color, bool hitting, bool force)
        {
            if (!force && _trailAppliedColor == color && _trailAppliedHitting == hitting)
            {
                return;
            }

            _trailAppliedColor = color;
            _trailAppliedHitting = hitting;

            Color brightCore = Color.Lerp(color, Color.white, hitting ? 0.48f : 0.25f);
            float outerAlpha = hitting ? 0.48f : 0.28f;
            float innerAlpha = hitting ? 0.96f : 0.72f;

            _outerColorKeys[0] = new GradientColorKey(color, 0f);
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

        private void SetFeedback(bool hittingNote, bool singingActive, Color color)
        {
            if (hittingNote) _particles.Play();
            else _particles.Stop();

            float desiredWidth = hittingNote
                ? OUTLINE_WIDTH
                : (singingActive ? SINGING_IDLE_OUTLINE_WIDTH : 0f);

            if (_hasFeedback && _color == color && Mathf.Approximately(_appliedOutlineWidth, desiredWidth)) return;
            _properties.SetFloat(OutlineWidthID, desiredWidth);
            _properties.SetColor(OutlineColorID, color);
            _renderer.SetPropertyBlock(_properties);
            foreach (var system in _particleSystems)
            {
                var main = system.main;
                main.startColor = color;
            }
            _color = color;
            _hasFeedback = true;
            _appliedOutlineWidth = desiredWidth;
        }

        public void Stop()
        {
            SetFeedback(hittingNote: false, singingActive: false, _color);
            _visualContainer.SetActive(false);
            ClearTrail();
        }

        public void Reset()
        {
            Stop();
            foreach (var system in _particleSystems) system.Clear();
            _positionRoot.localPosition = _initialPosition + _duetOffset;
            _needleTransform.localRotation = _initialRotation;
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
