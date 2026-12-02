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
        Renderer _keepRenderer;
        Renderer _emblemRenderer;
        MaterialPropertyBlock _block;

        Canvas _worldCanvas;
        Image _hpFillImage;
        TMP_Text _hpLabel;

        Color _baseColor;
        float _hitFlashTimer;
        int _lastIntHp = -1;
        float _lastRatio = -1f;

        public byte Owner { get; private set; }
        public Vector3 TurretMuzzleWorldPosition => _turretHead != null ? _turretHead.position : transform.position;

        /// <summary>Builds a complete procedural BaseView hierarchy parented to BattlefieldRoot.</summary>
        public static BaseView Create(Transform battlefieldRoot, byte owner, Vector3 localPos, float baseRadiusSim, TMP_FontAsset font)
        {
            var root = new GameObject(owner == SimConstants.OwnerA ? "Base_A_Azure" : "Base_B_Crimson");
            root.transform.SetParent(battlefieldRoot, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = owner == SimConstants.OwnerA ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);

            var view = root.AddComponent<BaseView>();
            view.Owner = owner;
            view.BuildVisuals(baseRadiusSim, font);
            return view;
        }

        void BuildVisuals(float radiusSim, TMP_FontAsset font)
        {
            _block = new MaterialPropertyBlock();
            _baseColor = Owner == SimConstants.OwnerA ? MiniVisualMaterials.TeamAColor : MiniVisualMaterials.TeamBColor;
            Material mat = MiniVisualMaterials.GetSharedOpaqueLit();

            // Broad fortress deck spanning 3 lanes visually
            GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "FortressBase";
            DestroyCol(deck);
            deck.transform.SetParent(transform, false);
            deck.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            deck.transform.localScale = new Vector3(7.2f, 0.7f, radiusSim * 1.8f);
            _keepRenderer = deck.GetComponent<MeshRenderer>();
            _keepRenderer.sharedMaterial = mat;
            MiniVisualMaterials.SetRendererColor(_keepRenderer, _block, Color.Lerp(_baseColor, new Color(0.25f, 0.28f, 0.35f), 0.35f));

            // Distinctive emblem spire (Shield tower for A, Tall Crimson Banner spire for B -> color-blind safe!)
            var turretGo = new GameObject("TurretHead");
            turretGo.transform.SetParent(transform, false);
            turretGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            _turretHead = turretGo.transform;

            GameObject turretBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
            turretBox.name = "TurretBarrel";
            DestroyCol(turretBox);
            turretBox.transform.SetParent(_turretHead, false);
            turretBox.transform.localPosition = new Vector3(0f, 0f, 0.35f);
            turretBox.transform.localScale = new Vector3(0.55f, 0.45f, 1.15f);
            Renderer tRend = turretBox.GetComponent<MeshRenderer>();
            tRend.sharedMaterial = mat;
            MiniVisualMaterials.SetRendererColor(tRend, _block, new Color(0.18f, 0.22f, 0.28f));

            GameObject crest = GameObject.CreatePrimitive(Owner == SimConstants.OwnerA ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            crest.name = Owner == SimConstants.OwnerA ? "ShieldEmblem" : "BannerEmblem";
            DestroyCol(crest);
            crest.transform.SetParent(transform, false);
            crest.transform.localPosition = new Vector3(0f, 1.55f, -0.35f);
            crest.transform.localScale = Owner == SimConstants.OwnerA ? new Vector3(1.1f, 0.16f, 1.1f) : new Vector3(0.95f, 1.1f, 0.16f);
            _emblemRenderer = crest.GetComponent<MeshRenderer>();
            _emblemRenderer.sharedMaterial = mat;
            MiniVisualMaterials.SetRendererColor(_emblemRenderer, _block, _baseColor);

            BuildWorldCanvas(font);
        }

        void BuildWorldCanvas(TMP_FontAsset font)
        {
            var canvasGo = new GameObject("BaseHpCanvas", typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(transform, false);
            canvasGo.transform.localPosition = new Vector3(0f, 2.75f, 0f);
            canvasGo.transform.localScale = Vector3.one * 0.022f;

            _worldCanvas = canvasGo.GetComponent<Canvas>();
            _worldCanvas.renderMode = RenderMode.WorldSpace;

            RectTransform rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(180f, 44f);

            var bgGo = new GameObject("Plate", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(rt, false);
            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.color = new Color(0.06f, 0.10f, 0.16f, 0.88f);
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
            fillRt.anchorMax = new Vector2(1f, 0.34f);
            fillRt.offsetMin = new Vector2(6f, 5f);
            fillRt.offsetMax = new Vector2(-6f, 0f);

            var textGo = new GameObject("HpText", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(rt, false);
            var tmp = textGo.GetComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
                tmp.fontSharedMaterial = font.material;
            }
            tmp.fontSize = 22f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            RectTransform txtRt = textGo.GetComponent<RectTransform>();
            txtRt.anchorMin = new Vector2(0f, 0.32f);
            txtRt.anchorMax = new Vector2(1f, 1f);
            txtRt.offsetMin = new Vector2(4f, 0f);
            txtRt.offsetMax = new Vector2(-4f, -2f);
            _hpLabel = tmp;
        }

        /// <summary>Flashes crimson/white briefly on base impact.</summary>
        public void TriggerHitFlash()
        {
            _hitFlashTimer = 0.09f;
            MiniVisualMaterials.SetRendererColor(_keepRenderer, _block, new Color(1f, 0.45f, 0.45f));
        }

        /// <summary>Updates base HP label, fill ratio, cracked/critical tint, and billboards HP canvas.</summary>
        public void UpdateBase(float hp, float maxHp, float deltaTime, Transform cameraTransform)
        {
            float ratio = maxHp > 0f ? Mathf.Clamp01(hp / maxHp) : 0f;

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= deltaTime;
                if (_hitFlashTimer <= 0f)
                {
                    ApplyDamageStateTint(ratio);
                }
            }
            else if (Mathf.Abs(ratio - _lastRatio) > 0.01f)
            {
                ApplyDamageStateTint(ratio);
            }

            _lastRatio = ratio;
            if (_hpFillImage != null)
            {
                _hpFillImage.rectTransform.anchorMax = new Vector2(Mathf.Max(0.01f, ratio), 0.34f);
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

        /// <summary>Rotates turret head smoothly toward last attacked world target position.</summary>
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
