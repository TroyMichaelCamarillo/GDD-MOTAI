using UnityEngine;

public class UltimateIndicator : MonoBehaviour
{
    [SerializeField]
    private UnityEngine.UI.Image _UltForeground;
    
    private UltimateCharge _ult;
    private bool _mayUlt = false;

    void Update()
    {
        // Only look for a player if we haven't found one yet
        if (!_mayUlt)
        {
            GameObject _ultimateController = GameObject.Find("UltimateController");
            if (_ultimateController != null)
            {
                _ult = _ultimateController.GetComponent<UltimateCharge>();
                if (_ult != null)
                {
                    _mayUlt = true;
                }
            }
        }

        // Update health bar if we have a player
        if (_mayUlt && _ult != null)
        {
            _UltForeground.fillAmount = (_ult.ultPrecent());
            if (_ult.ultPrecent() == 1)
            {
                _UltForeground.color = Color.white;
            }
            else
            {
                _UltForeground.color = Color.yellow;
            }
        }
        
        
    }
}