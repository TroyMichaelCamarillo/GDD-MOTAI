using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class StatusFlags : MonoBehaviour
{
    public bool IsLevitating { get; private set; }

    private Coroutine _levitateRoutine;

    public void SetLevitating(bool value)
    {
        IsLevitating = value;
    }

    public void SetLevitatingFor(float duration)
    {
        if (_levitateRoutine != null) StopCoroutine(_levitateRoutine);
        _levitateRoutine = StartCoroutine(LevitateTimer(duration));
    }

    private IEnumerator LevitateTimer(float duration)
    {
        IsLevitating = true;
        yield return new WaitForSeconds(Mathf.Max(0f, duration));
        IsLevitating = false;
        _levitateRoutine = null;
    }
}
