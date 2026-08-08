using UnityEngine;
using UnityEngine.UI;

public class ImageStar : MonoBehaviour
{
    [SerializeField] Image imageStar;
    [SerializeField] float minAlpha = 0.2f;
    [SerializeField] float maxAlpha = 1f;
    [SerializeField] float minTwinkleTime = 0.2f;
    [SerializeField] float maxTwinkleTime = 1.0f;

    float targetAlpha;
    float timer;

    void Start()
    {
        targetAlpha = Random.Range(minAlpha, maxAlpha);
        timer = Random.Range(minTwinkleTime, maxTwinkleTime);
    }

    void Update()
    {
        timer -= Time.deltaTime;

        if (timer <= 0f)
        {
            targetAlpha = Random.Range(minAlpha, maxAlpha);
            timer = Random.Range(minTwinkleTime, maxTwinkleTime);
        }

        Color color = imageStar.color;
        color.a = Mathf.MoveTowards(
            color.a,
            targetAlpha,
            Time.deltaTime
        );

        imageStar.color = color;
    }
}
