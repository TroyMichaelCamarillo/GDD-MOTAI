using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Collections;

public class AttackTextSpawner : MonoBehaviour
{
    [Header("Text Settings")]
    [SerializeField] private bool _useWorldSpace = true;
    [SerializeField] private string _textPrefix = "PUNCH! #";
    [SerializeField] private Color _textColor = Color.yellow;
    [SerializeField] private float _fontSize = 24f;
    [SerializeField] private Font _font;
    
    [Header("Animation Settings")]
    [SerializeField] private Vector2 _spawnOffset = new Vector2(-1f, 0.5f);
    [SerializeField] private Vector2 _moveDirection = new Vector2(0f, 1f);
    [SerializeField] private float _moveDistance = 2f;
    [SerializeField] private float _animationDuration = 1.5f;
    [SerializeField] private AnimationCurve _movementCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f));
    [SerializeField] private AnimationCurve _fadeCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
    
    private SumakaBasicAttack _basicAttack;
    private Camera _camera;
    private Canvas _canvas;
    private int _punchCounter = 0;
    
    void Start()
    {
        SetupComponents();
        StartCoroutine(MonitorBasicAttacks());
    }
    
    private void SetupComponents()
    {
        _basicAttack = GetComponent<SumakaBasicAttack>();
        _camera = Camera.main;
        
        // Find or create canvas for UI text
        _canvas = FindFirstObjectByType<Canvas>();
        if (_canvas == null && !_useWorldSpace)
        {
            GameObject canvasObj = new GameObject("AttackTextCanvas");
            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();
        }
    }
    
    private IEnumerator MonitorBasicAttacks()
    {
        bool wasAttacking = false;
        
        while (true)
        {
            if (_basicAttack != null)
            {
                bool isAttacking = _basicAttack.IsAttacking();
                
                // Detect the start of an attack (transition from not attacking to attacking)
                if (isAttacking && !wasAttacking)
                {
                    _punchCounter++;
                    SpawnAttackText();
                }
                
                wasAttacking = isAttacking;
            }
            
            yield return new WaitForSeconds(0.1f); // Check 10 times per second
        }
    }
    
    private void SpawnAttackText()
    {
        Vector3 spawnPosition = transform.position + (Vector3)_spawnOffset;
        string displayText = _textPrefix + _punchCounter;
        
        if (_useWorldSpace)
        {
            SpawnWorldSpaceText(spawnPosition, displayText);
        }
        else
        {
            SpawnUIText(spawnPosition, displayText);
        }
    }
    
    private void SpawnWorldSpaceText(Vector3 worldPosition, string text)
    {
        GameObject textObj = CreateTextObject(text, true);
        textObj.transform.position = worldPosition;
        
        StartCoroutine(AnimateText(textObj, worldPosition));
    }
    
    private void SpawnUIText(Vector3 worldPosition, string text)
    {
        if (_canvas == null) return;
        
        Vector2 screenPosition = _camera.WorldToScreenPoint(worldPosition);
        
        GameObject textObj = CreateTextObject(text, false);
        textObj.transform.SetParent(_canvas.transform, false);
        
        RectTransform rectTransform = textObj.GetComponent<RectTransform>();
        rectTransform.position = screenPosition;
        
        StartCoroutine(AnimateUIText(textObj, screenPosition));
    }
    
    private GameObject CreateTextObject(string text, bool worldSpace)
    {
        GameObject textObj = new GameObject("AttackText");
        
        if (worldSpace)
        {
            TextMeshPro textMesh = textObj.AddComponent<TextMeshPro>();
            textMesh.text = text;
            textMesh.color = _textColor;
            textMesh.fontSize = _fontSize;
            textMesh.alignment = TextAlignmentOptions.Center;
            
            if (_font != null)
            {
                textMesh.font = Resources.Load<TMP_FontAsset>("Fonts & Materials/" + _font.name);
            }
        }
        else
        {
            TextMeshProUGUI textMesh = textObj.AddComponent<TextMeshProUGUI>();
            textMesh.text = text;
            textMesh.color = _textColor;
            textMesh.fontSize = _fontSize;
            textMesh.alignment = TextAlignmentOptions.Center;
            
            if (_font != null)
            {
                textMesh.font = Resources.Load<TMP_FontAsset>("Fonts & Materials/" + _font.name);
            }
        }
        
        return textObj;
    }
    
    private IEnumerator AnimateText(GameObject textObj, Vector3 startPosition)
    {
        Vector3 endPosition = startPosition + (Vector3)(_moveDirection.normalized * _moveDistance);
        float elapsedTime = 0f;
        
        TextMeshPro textMesh = textObj.GetComponent<TextMeshPro>();
        Color originalColor = textMesh.color;
        
        while (elapsedTime < _animationDuration)
        {
            float progress = elapsedTime / _animationDuration;
            
            // Animate position
            float moveProgress = _movementCurve.Evaluate(progress);
            textObj.transform.position = Vector3.Lerp(startPosition, endPosition, moveProgress);
            
            // Animate alpha
            float fadeProgress = _fadeCurve.Evaluate(progress);
            Color newColor = originalColor;
            newColor.a = fadeProgress;
            textMesh.color = newColor;
            
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        Destroy(textObj);
    }
    
    private IEnumerator AnimateUIText(GameObject textObj, Vector2 startPosition)
    {
        Vector2 endPosition = startPosition + (_moveDirection.normalized * _moveDistance * 50f); // Scale for UI
        float elapsedTime = 0f;
        
        TextMeshProUGUI textMesh = textObj.GetComponent<TextMeshProUGUI>();
        RectTransform rectTransform = textObj.GetComponent<RectTransform>();
        Color originalColor = textMesh.color;
        
        while (elapsedTime < _animationDuration)
        {
            float progress = elapsedTime / _animationDuration;
            
            // Animate position
            float moveProgress = _movementCurve.Evaluate(progress);
            rectTransform.position = Vector2.Lerp(startPosition, endPosition, moveProgress);
            
            // Animate alpha
            float fadeProgress = _fadeCurve.Evaluate(progress);
            Color newColor = originalColor;
            newColor.a = fadeProgress;
            textMesh.color = newColor;
            
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        Destroy(textObj);
    }
    
    public void ResetCounter()
    {
        _punchCounter = 0;
    }
}