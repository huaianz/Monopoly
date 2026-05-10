using UnityEngine;
using UnityEngine.UI;

public class NumberScroll : MonoBehaviour
{
    public Text targetText; // Ҫ��ʾ���ֵ��ı�
    public float scrollSpeed = 5f; // �������ٶȣ�Խ��Խ��

    private float currentValue; // �ĳ�float����������ɵ��м�ֵ������ת������
    private int targetValue;
    private bool isScrolling = false;

    // ����������ǰ׺
    private string displayPrefix = "";

    void Start()
    {
        // ���ûָ�����Զ���ȡ��ǰ�����Text
        if (targetText == null)
            targetText = GetComponent<Text>();

        currentValue = 0;
        targetValue = 0;
    }

    void Update()
    {
        if (isScrolling)
        {
            // ƽ���Ĵӵ�ǰ��ֵ������Ŀ����ֵ����float�������
            currentValue = Mathf.Lerp(currentValue, targetValue, Time.deltaTime * scrollSpeed);

            // �쵽Ŀ���ʱ��ֱ��ֹͣ�����ⶶ��
            if (Mathf.Abs(currentValue - targetValue) < 1)
            {
                currentValue = targetValue;
                isScrolling = false;
            }

            // ����ĳɴ���ǰ׺��
            targetText.text = $"{displayPrefix}{currentValue}";
        }
    }

    // ����½�ҵ�ʱ�򣬵��������������
    public void UpdateGold(int newGold, string prefix = "")
    {
        targetValue = newGold;
        displayPrefix = prefix; // ����ǰ׺
        isScrolling = true;
    }



}