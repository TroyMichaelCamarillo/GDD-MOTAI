using UnityEngine;
using UnityEngine.UI;

// Simple runtime-created HUD for San Pablo's alt-fire charge
public class SanPabloAltFireHUD : MonoBehaviour
{
    private GameObject _root;
    private Image _fillImage;

    private void Awake()
    {
        EnsureUI();
        Hide();
    }

    private void EnsureUI()
    {
        if (_root != null) return;

        // try to reuse existing Canvas
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            GameObject cgo = new GameObject("SanPabloHUD_Canvas");
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            cgo.AddComponent<CanvasScaler>();
            cgo.AddComponent<GraphicRaycaster>();
        }

        // Root panel for the charge bar
        _root = new GameObject("SanPabloAltFire_HUD");
        _root.transform.SetParent(canvas.transform, false);

        RectTransform rt = _root.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(220f, 28f);
        rt.anchoredPosition = new Vector2(0f, 24f);

        // background
        GameObject bg = new GameObject("bg");
        bg.transform.SetParent(_root.transform, false);
        var bgRt = bg.AddComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one; bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
        var bgImg = bg.AddComponent<Image>();
        bgImg.color = new Color(0f, 0f, 0f, 0.55f);

        // fill
        GameObject fill = new GameObject("fill");
        fill.transform.SetParent(_root.transform, false);
        var fillRt = fill.AddComponent<RectTransform>();
        fillRt.anchorMin = new Vector2(0f, 0.12f);
        fillRt.anchorMax = new Vector2(0f, 0.88f);
        fillRt.pivot = new Vector2(0f, 0.5f);
        fillRt.anchoredPosition = new Vector2(6f, 0f);
        fillRt.sizeDelta = new Vector2(208f, 18f);
        _fillImage = fill.AddComponent<Image>();
        _fillImage.color = new Color(0.0f, 0.7f, 1f, 0.95f);

        // Mask so fill grows
        var mask = bg.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        // initial width to zero
        _fillImage.type = Image.Type.Simple;
        _fillImage.fillMethod = Image.FillMethod.Horizontal;
        _fillImage.fillOrigin = 0;
        _fillImage.fillAmount = 0f;
    }

    public void Show()
    {
        EnsureUI();
        if (_root != null) _root.SetActive(true);
    }

    public void Hide()
    {
        if (_root != null) _root.SetActive(false);
    }

    // normalized 0..1
    public void SetCharge(float t)
    {
        EnsureUI();
        t = Mathf.Clamp01(t);
        if (_fillImage != null)
        {
            _fillImage.fillAmount = t;
        }
    }
}
