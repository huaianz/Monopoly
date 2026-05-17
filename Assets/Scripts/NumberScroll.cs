using UnityEngine;
using UnityEngine.UI;

public class NumberScroll : MonoBehaviour
{
    public Text targetText;
    public float scrollSpeed = 5f;

    private float currentValue;
    private int targetValue;
    private bool isScrolling = false;


    private string displayPrefix = "";

    void Start()
    {

        if (targetText == null)
            targetText = GetComponent<Text>();

        currentValue = 0;
        targetValue = 0;
    }

    void Update()
    {
        if (isScrolling)
        {

            currentValue = Mathf.Lerp(currentValue, targetValue, Time.deltaTime * scrollSpeed);


            if (Mathf.Abs(currentValue - targetValue) < 1)
            {
                currentValue = targetValue;
                isScrolling = false;
            }


            targetText.text = $"{displayPrefix}{(int)currentValue}";
        }
    }


    public void UpdateGold(int newGold, string prefix = "")
    {
        targetValue = newGold;
        displayPrefix = prefix;
        isScrolling = true;
    }



}