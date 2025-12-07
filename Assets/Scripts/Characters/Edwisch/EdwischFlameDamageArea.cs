using UnityEngine;
using System;

// Deprecated and intentionally left as a no-op to keep old scenes compiling.
[AddComponentMenu("")]
public class EdwischFlameDamageArea : MonoBehaviour
{
    [SerializeField] private bool _showWarningInConsole = false;

    private void OnEnable()
    {
        if (_showWarningInConsole)
        {
            Debug.LogWarning("EdwischFlameDamageArea is deprecated and does nothing now. You can safely remove it from this GameObject.", this);
        }
    }
}
