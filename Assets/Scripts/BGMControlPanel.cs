using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class BGMControlPanel : MonoBehaviour
{
    [Header("Button References")]
    [SerializeField] private Button playPauseButton;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Button loopModeButton;

    [Header("Icon References")]
    [SerializeField] private Sprite playIcon;
    [SerializeField] private Sprite pauseIcon;
    [SerializeField] private Sprite listLoopIcon;
    [SerializeField] private Sprite singleLoopIcon;

    [Header("UI References")]
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private Text currentClipNameText;
    [SerializeField] private Image playPauseButtonImage;
    [SerializeField] private Image loopModeButtonImage;

    private void Start()
    {
        InitializeUI();
        RegisterEvents();
        UpdateUI();
    }

    private void OnDestroy()
    {
        UnregisterEvents();
    }

    private void InitializeUI()
    {
        if (volumeSlider != null)
        {
            volumeSlider.minValue = 0f;
            volumeSlider.maxValue = 1f;
        }
    }

    private void RegisterEvents()
    {
        if (BGMManager.Instance == null) return;

        if (playPauseButton != null)
            playPauseButton.onClick.AddListener(BGMManager.Instance.TogglePlayPause);

        if (previousButton != null)
            previousButton.onClick.AddListener(BGMManager.Instance.Previous);

        if (nextButton != null)
            nextButton.onClick.AddListener(BGMManager.Instance.Next);

        if (loopModeButton != null)
            loopModeButton.onClick.AddListener(BGMManager.Instance.ToggleLoopMode);

        if (volumeSlider != null)
            volumeSlider.onValueChanged.AddListener(BGMManager.Instance.SetVolume);

        BGMManager.Instance.OnClipChanged += UpdateClipName;
        BGMManager.Instance.OnPlayStateChanged += UpdatePlayPauseIcon;
        BGMManager.Instance.OnVolumeChanged += UpdateVolumeSlider;
        BGMManager.Instance.OnLoopModeChanged += UpdateLoopModeIcon;
    }

    private void UnregisterEvents()
    {
        if (BGMManager.Instance == null) return;

        BGMManager.Instance.OnClipChanged -= UpdateClipName;
        BGMManager.Instance.OnPlayStateChanged -= UpdatePlayPauseIcon;
        BGMManager.Instance.OnVolumeChanged -= UpdateVolumeSlider;
        BGMManager.Instance.OnLoopModeChanged -= UpdateLoopModeIcon;
    }

    private void UpdateUI()
    {
        if (BGMManager.Instance == null) return;

        UpdateClipName();
        UpdatePlayPauseIcon(BGMManager.Instance.IsPlaying);
        UpdateVolumeSlider(BGMManager.Instance.Volume);
        UpdateLoopModeIcon(BGMManager.Instance.CurrentLoopMode);
    }

    private void UpdateClipName()
    {
        if (currentClipNameText != null)
        {
            currentClipNameText.text = BGMManager.Instance.CurrentClipName;
        }
    }

    private void UpdatePlayPauseIcon(bool isPlaying)
    {
        if (playPauseButtonImage != null)
        {
            playPauseButtonImage.sprite = isPlaying ? pauseIcon : playIcon;
        }
    }

    private void UpdateVolumeSlider(float volume)
    {
        if (volumeSlider != null)
        {
            volumeSlider.SetValueWithoutNotify(volume);
        }
    }

    private void UpdateLoopModeIcon(LoopMode loopMode)
    {
        if (loopModeButtonImage != null)
        {
            loopModeButtonImage.sprite = loopMode == LoopMode.ListLoop ? listLoopIcon : singleLoopIcon;
        }
    }
}