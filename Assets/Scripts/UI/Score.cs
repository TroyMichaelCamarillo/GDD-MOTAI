using TMPro;
using UnityEngine;

public class Score : MonoBehaviour
{
    [SerializeField] public TextMeshProUGUI _score;
    private float _currentScore = 0f;

    void Start()
    {
        _score.text = _currentScore.ToString();
    }

    // New public property exposing current score and updating UI when set
    public float CurrentScore
    {
        get => _currentScore;
        set
        {
            _currentScore = value;
            if (_score != null)
                _score.text = _currentScore.ToString();
        }
    }

    public void AddScore(float score)
    {
        _currentScore += score;
        _score.text = _currentScore.ToString();
    }
}
