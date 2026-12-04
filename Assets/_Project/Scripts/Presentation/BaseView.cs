using Lanefront.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lanefront.Presentation
{
    /// <summary>Base structure and rotating turret view with world-space billboarded HP bar and damage states.</summary>
    public sealed class BaseView : MonoBehaviour
    {
        Transform _turretHead;
        Transform _visualGroup;
        Renderer _keepRenderer;
        Renderer _emblemRenderer;
        MaterialPropertyBlock _block;

        Canvas _worldCanvas;
        Image _hpFillImage;
        TMP_Text _hpLabel;

        Color _baseColor;
        float _hitFlashTimer;
        float _impactShakeTimer;
        float _turretRecoil;
        int _lastIntHp = -1;
        float _lastRatio = -1f;

        bool _isKingTower = true;
        bool _isAwake = true;
        bool _collapsed;

        public byte Owner { get; private set; }
        public byte Lane { get; private set; }
        public bool IsKingTower => _isKingTower;
        public Vector3 TurretMuzzleWorldPosition => _turretHead != null ? _turretHead.position : transform.position;

        /// <summary>Builds a complete procedural BaseView (3000 HP King Keep or 1500 HP Lane Guard Tower) parented to BattlefieldRoot.</summary>
        public static BaseView Create(Transform battlefieldRoot, byte owner, Vector3 localPos, float baseRadiusSim, TMP_FontAsset font, byte lane = 1, bool isKingTower = true)
        {
            string tag = isKingTower ? "King" : (lane == 0 ? "Left" : "Right");
            var root = new GameObject($"{(owner == SimConstants.OwnerA ? "TowerA" : "TowerB")}_{tag}");
            root.transform.SetParent(battlefieldRoot, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = owner == SimConstants.OwnerA ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);

            var view = root.AddComponent<BaseView>();
            view.Owner = owner;
            view.Lane = lane;
            view._isKingTower = isKingTower;
            view._isAwake = !isKingTower;
            view.BuildVisuals(baseRadiusSim, font);
            if (isKingTower)
            {
                view.SetKingAwake(false);
            }
            return view;
        }

        void BuildVisuals(float radiusSim, TMP_FontAsset font)
        {
            _block = new MaterialPropertyBlock();
            _baseColor = Owner == SimConstants.OwnerA ? MiniVisualMaterials.TeamAColor : MiniVisualMaterials.TeamBColor;
            Material mat = MiniVisualMaterials.GetSharedOpaqueLit();
            Color stoneCol = new Color(0.55f, 0.56f, 0.60f);
            Color goldCol = new Color(0.95f, 0.76f, 0.24f);

            var groupGo = new GameObject("VisualGroup");
            groupGo.transform.SetParent(transform, false);
            _visualGroup = groupGo.transform;

            if (_isKingTower)
            {
                // Grand Middle King Fortress Keep (3000 HP)
                GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
                deck.name = "KingFortressBase";
                DestroyCol(deck);
                deck.transform.SetParent(_visualGroup, false);
                deck.transform.localPosition = new Vector3(0f, 0.44f, 0f);
                deck.transform.localScale = new Vector3(2.85f, 0.88f, radiusSim * 1.85f);
                _keepRenderer = deck.GetComponent<MeshRenderer>();
                _keepRenderer.sharedMaterial = mat;
                MiniVisualMaterials.SetRendererColor(_keepRenderer, _block, Color.Lerp(_baseColor, stoneCol, 0.42f));

                // Corner battlements
                for (int c = 0; c < 2; c++)
                {
                    float bx = c == 0 ? -1.15f : 1.15f;
                    GameObject parapet = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    parapet.name = $"KingParapet_{c}";
                    DestroyCol(parapet);
                    parapet.transform.SetParent(_visualGroup, false);
                    parapet.transform.localPosition = new Vector3(bx, 0.98f, 0.35f);
                    parapet.transform.localScale = new Vector3(0.45f, 0.42f, 0.65f);
                    Renderer pr = parapet.GetComponent<MeshRenderer>();
                    pr.sharedMaterial = mat;
                    MiniVisualMaterials.SetRendererColor(pr, _block, stoneCol);
                }

                // Golden Crown Emblem on King Tower
                GameObject crown = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                crown.name = "KingCrownSpire";
                DestroyCol(crown);
                crown.transform.SetParent(_visualGroup, false);
                crown.transform.localPosition = new Vector3(0f, 1.72f, -0.35f);
                crown.transform.localScale = new Vector3(0.95f, 0.24f, 0.95f);
                Renderer crRend = crown.GetComponent<MeshRenderer>();
                crRend.sharedMaterial = mat;
                MiniVisualMaterials.SetRendererColor(crRend, _block, goldCol);
            }
            else
            {
                // Side Lane Guard Watchtower (1500 HP)
                GameObject spire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                spire.name = "SideWatchtower";
                DestroyCol(spire);
                spire.transform.SetParent(_visualGroup, false);
                spire.transform.localPosition = new Vector3(0f, 0.42f, 0f);
                spire.transform.localScale = new Vector3(radiusSim * 1.90f, 0.42f, radiusSim * 1.90f);
                _keepRenderer = spire.GetComponent<MeshRenderer>();
                _keepRenderer.sharedMaterial = mat;
                MiniVisualMaterials.SetRendererColor(_keepRenderer, _block, Color.Lerp(_baseColor, stoneCol, 0.48f));
            }

            // Rotating Turret Head & Barrel
            var turretGo = new GameObject("TurretHead");
            turretGo.transform.SetParent(_visualGroup, false);
            turretGo.transform.localPosition = new Vector3(0f, _isKingTower ? 1.15f : 1.02f, 0f);
            _turretHead = turretGo.transform;

            GameObject turretBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
            turretBox.name = "TurretBarrel";
            DestroyCol(turretBox);
            turretBox.transform.SetParent(_turretHead, false);
            turretBox.transform.localPosition = new Vector3(0f, 0f, 0.34f);
            turretBox.transform.localScale = _isKingTower ? new Vector3(0.55f, 0.45f, 1.15f) : new Vector3(0.36f, 0.30f, 0.90f);
            Renderer tRend = turretBox.GetComponent<MeshRenderer>();
            tRend.sharedMaterial = mat;
            MiniVisualMaterials.SetRendererColor(tRend, _block, new Color(0.18f, 0.22f, 0.28f));

            GameObject crest = GameObject.CreatePrimitive(Owner == SimConstants.OwnerA ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            crest.name = Owner == SimConstants.OwnerA ? "ShieldEmblem" : "BannerEmblem";
            DestroyCol(crest);
            crest.transform.SetParent(_visualGroup, false);
            crest.transform.localPosition = new Vector3(0f, _isKingTower ? 1.38f : 1.24f, -0.30f);
            crest.transform.localScale = Owner == SimConstants.OwnerA ? new Vector3(0.92f, 0.14f, 0.92f) : new Vector3(0.82f, 0.90f, 0.14f);
            _emblemRenderer = crest.GetComponent<MeshRenderer>();
            _emblemRenderer.sharedMaterial = mat;
            MiniVisualMaterials.SetRendererColor(_emblemRenderer, _block, _baseColor);

            BuildWorldCanvas(font);
        }

        void BuildWorldCanvas(TMP_FontAsset font)
        {
            var canvasGo = new GameObject("BaseHpCanvas", typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(transform, false);
            canvasGo.transform.localPosition = new Vector3(0f, _isKingTower ? 2.40f : 1.98f, 0f);
            canvasGo.transform.localScale = Vector3.one * (_isKingTower ? 0.0135f : 0.012f);

            _worldCanvas = canvasGo.GetComponent<Canvas>();
            _worldCanvas.renderMode = RenderMode.WorldSpace;

            RectTransform rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(116f, 38f);

            var bgGo = new GameObject("Plate", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(rt, false);
            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.color = new Color(0.06f, 0.10f, 0.16f, 0.86f);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(rt, false);
            _hpFillImage = fillGo.GetComponent<Image>();
            _hpFillImage.color = _baseColor;
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(1f, 0.28f);
            fillRt.offsetMin = new Vector2(4f, 3f);
            fillRt.offsetMax = new Vector2(-4f, 0f);

            var textGo = new GameObject("HpText", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(rt, false);
            var tmp = textGo.GetComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
                tmp.fontSharedMaterial = font.material;
            }
            tmp.fontSize = 23f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            RectTransform txtRt = textGo.GetComponent<RectTransform>();
            txtRt.anchorMin = new Vector2(0f, 0.28f);
            txtRt.anchorMax = new Vector2(1f, 1f);
            txtRt.offsetMin = new Vector2(3f, 0f);
            txtRt.offsetMax = new Vector2(-3f, -1f);
            _hpLabel = tmp;
        }

        /// <summary>Flashes crimson/white briefly and triggers tactile fortress micro-tremor on base impact.</summary>
        public void TriggerHitFlash()
        {
            _hitFlashTimer = 0.09f;
            _impactShakeTimer = 0.16f;
            MiniVisualMaterials.SetRendererColor(_keepRenderer, _block, new Color(1f, 0.45f, 0.45f));
        }

        /// <summary>Sets whether the middle King Tower turret is awakened and raised above battlements.</summary>
        public void SetKingAwake(bool awake)
        {
            if (!_isKingTower || _isAwake == awake)
            {
                return;
            }

            _isAwake = awake;
            if (_turretHead != null)
            {
                float targetY = awake ? 1.15f : 0.72f;
                _turretHead.localPosition = new Vector3(0f, targetY, -_turretRecoil);
                _turretHead.localScale = awake ? Vector3.one : new Vector3(0.86f, 0.65f, 0.86f);
            }
        }

        /// <summary>Updates base HP label, fill ratio, collapse ruins on destruction, recoil recovery, and billboards HP canvas.</summary>
        public void UpdateBase(float hp, float maxHp, float deltaTime, Transform cameraTransform)
        {
            float ratio = maxHp > 0f ? Mathf.Clamp01(hp / maxHp) : 0f;
            bool shouldCollapse = hp <= 0f;
            if (_collapsed != shouldCollapse)
            {
                _collapsed = shouldCollapse;
                if (_visualGroup != null)
                {
                    _visualGroup.localScale = shouldCollapse ? new Vector3(1f, 0.18f, 1f) : Vector3.one;
                }
                if (_worldCanvas != null)
                {
                    _worldCanvas.gameObject.SetActive(!shouldCollapse);
                }
            }

            if (_turretRecoil > 0f && _turretHead != null)
            {
                _turretRecoil = Mathf.Max(0f, _turretRecoil - deltaTime * 1.4f);
                float baseH = _isKingTower ? (_isAwake ? 1.15f : 0.72f) : 1.02f;
                _turretHead.localPosition = new Vector3(0f, baseH, -_turretRecoil);
            }

            if (_visualGroup != null)
            {
                if (_impactShakeTimer > 0f)
                {
                    _impactShakeTimer = Mathf.Max(0f, _impactShakeTimer - deltaTime);
                    float amp = (_impactShakeTimer / 0.16f) * 0.14f;
                    float wave = Mathf.Sin(Time.time * 64f);
                    _visualGroup.localPosition = new Vector3(wave * amp, Mathf.Abs(wave) * amp * 0.35f, 0f);
                }
                else
                {
                    _visualGroup.localPosition = Vector3.zero;
                }
            }

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= deltaTime;
                if (_hitFlashTimer <= 0f)
                {
                    ApplyDamageStateTint(ratio);
                }
            }
            else if (Mathf.Abs(ratio - _lastRatio) > 0.01f || ratio < 0.25f)
            {
                ApplyDamageStateTint(ratio);
            }

            _lastRatio = ratio;
            if (_hpFillImage != null)
            {
                _hpFillImage.rectTransform.anchorMax = new Vector2(Mathf.Max(0.01f, ratio), 0.28f);
            }

            int intHp = Mathf.Max(0, Mathf.CeilToInt(hp));
            if (intHp != _lastIntHp && _hpLabel != null)
            {
                _lastIntHp = intHp;
                _hpLabel.SetText("{0}", intHp);
            }

            if (_worldCanvas != null && cameraTransform != null)
            {
                _worldCanvas.transform.rotation = cameraTransform.rotation;
            }
        }

        /// <summary>Rotates turret head smoothly toward last attacked world target position and kicks turret barrel recoil.</summary>
        public void AimTurretToward(Vector3 worldTargetPos)
        {
            if (_turretHead == null)
            {
                return;
            }

            Vector3 dir = worldTargetPos - _turretHead.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-5f)
            {
                _turretHead.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }

            _turretRecoil = 0.22f;
            _turretHead.localPosition = new Vector3(0f, _isKingTower ? 1.15f : 1.02f, -_turretRecoil);
        }

        void ApplyDamageStateTint(float ratio)
        {
            Color tint = ratio < 0.20f
                ? Color.Lerp(Color.red, Color.black, 0.45f)
                : (ratio < 0.50f
                    ? Color.Lerp(_baseColor, new Color(0.28f, 0.22f, 0.20f), 0.65f)
                    : Color.Lerp(_baseColor, new Color(0.25f, 0.28f, 0.35f), 0.35f));

            MiniVisualMaterials.SetRendererColor(_keepRenderer, _block, tint);
        }

        static void DestroyCol(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(c);
                }
                else
                {
                    DestroyImmediate(c);
                }
            }
        }
    }
}
