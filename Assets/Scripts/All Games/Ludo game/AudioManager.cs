using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    [SerializeField] private Toggle soundToggle;  
    [SerializeField] private Toggle musicToggle;            
    [SerializeField] private AudioSource musicAudioSource;
    
    // References to game audio sources
    [SerializeField] private AudioSource diceAudio;
    [SerializeField] private AudioSource piecesMovingAudio;
    [SerializeField] private AudioSource safeZoneAudio;
    [SerializeField] private AudioSource capturingPiecesAudio;
    [SerializeField] private AudioSource homeAudio;
    [SerializeField] private AudioSource clickAudio;

    private static bool isSfxOn = true;
    private static bool isMusicOn = true;

    void Awake()
    {
        isSfxOn = PlayerPrefs.GetInt("SFXOn", 1) == 1;
        isMusicOn = PlayerPrefs.GetInt("MusicOn", 1) == 1;
    }

    void Start()
    {
        if (soundToggle != null)
        {
            soundToggle.isOn = isSfxOn;
            soundToggle.onValueChanged.AddListener(OnSFXToggleChanged);
        }

        if (musicToggle != null)
        {
            musicToggle.isOn = isMusicOn;
            musicToggle.onValueChanged.AddListener(OnMusicToggleChanged);
        }

        ApplyAudioStates();

        if (isMusicOn && musicAudioSource != null && !musicAudioSource.isPlaying)
        {
            musicAudioSource.Play();
        }
    }

    void OnEnable()
    {
        ApplyAudioStates();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSFXToggleChanged(bool isOn)
    {
        isSfxOn = isOn;
        PlayerPrefs.SetInt("SFXOn", isSfxOn ? 1 : 0);
        PlayerPrefs.Save();
        ApplyAudioStates();
    }

    private void OnMusicToggleChanged(bool isOn)
    {
        isMusicOn = isOn;
        PlayerPrefs.SetInt("MusicOn", isMusicOn ? 1 : 0);
        PlayerPrefs.Save();
        ApplyAudioStates();

        if (isMusicOn && musicAudioSource != null && !musicAudioSource.isPlaying)
        {
            musicAudioSource.Play();
        }
    }

    private void ApplyAudioStates()
    {
        // Apply SFX mute state to all sound effect audio sources
        if (diceAudio != null)
            diceAudio.mute = !isSfxOn;
            
        if (piecesMovingAudio != null)
            piecesMovingAudio.mute = !isSfxOn;
            
        if (safeZoneAudio != null)
            safeZoneAudio.mute = !isSfxOn;
            
        if (capturingPiecesAudio != null)
            capturingPiecesAudio.mute = !isSfxOn;
            
        if (homeAudio != null)
            homeAudio.mute = !isSfxOn;
            
        if (clickAudio != null)
            clickAudio.mute = !isSfxOn;

        // Apply Music mute state to background music
        if (musicAudioSource != null)
            musicAudioSource.mute = !isMusicOn;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyAudioStates();
    }

    // Public methods for other scripts
    
    // Dice audio methods
    public void PlayDiceSound(AudioClip clip = null)
    {
        if (diceAudio != null && isSfxOn)
        {
            if (clip != null)
                diceAudio.PlayOneShot(clip);
            else if (!diceAudio.isPlaying)
                diceAudio.Play();
        }
    }
    
    public void StopDiceSound()
    {
        if (diceAudio != null && diceAudio.isPlaying)
        {
            diceAudio.Stop();
        }
    }
    
    // Pieces moving audio methods
    public void PlayPiecesMovingSound(AudioClip clip = null)
    {
        if (piecesMovingAudio != null && isSfxOn)
        {
            if (clip != null)
                piecesMovingAudio.PlayOneShot(clip);
            else if (!piecesMovingAudio.isPlaying)
                piecesMovingAudio.Play();
        }
    }
    
    public void StopPiecesMovingSound()
    {
        if (piecesMovingAudio != null && piecesMovingAudio.isPlaying)
        {
            piecesMovingAudio.Stop();
        }
    }
    
    // Safe zone audio methods
    public void PlaySafeZoneSound(AudioClip clip = null)
    {
        if (safeZoneAudio != null && isSfxOn)
        {
            if (clip != null)
                safeZoneAudio.PlayOneShot(clip);
            else if (!safeZoneAudio.isPlaying)
                safeZoneAudio.Play();
        }
    }
    
    // Capturing pieces audio methods
    public void PlayCapturingSound(AudioClip clip = null)
    {
        if (capturingPiecesAudio != null && isSfxOn)
        {
            if (clip != null)
                capturingPiecesAudio.PlayOneShot(clip);
            else if (!capturingPiecesAudio.isPlaying)
                capturingPiecesAudio.Play();
        }
    }
    
    // Home audio methods
    public void PlayHomeSound(AudioClip clip = null)
    {
        if (homeAudio != null && isSfxOn)
        {
            if (clip != null)
                homeAudio.PlayOneShot(clip);
            else if (!homeAudio.isPlaying)
                homeAudio.Play();
        }
    }
    
    // Click audio methods
    public void PlayClickSound(AudioClip clip = null)
    {
        if (clickAudio != null && isSfxOn)
        {
            if (clip != null)
                clickAudio.PlayOneShot(clip);
            else if (!clickAudio.isPlaying)
                clickAudio.Play();
        }
    }



    public void PlayMusic()
    {
        if (musicAudioSource != null && isMusicOn && !musicAudioSource.isPlaying)
        {
            musicAudioSource.Play();
        }
    }

    public void StopMusic()
    {
        if (musicAudioSource != null)
        {
            musicAudioSource.Stop();
        }
    }
    
    // Helper method to check if SFX is enabled
    public bool IsSfxEnabled()
    {
        return isSfxOn;
    }
    
    // Helper method to check if Music is enabled
    public bool IsMusicEnabled()
    {
        return isMusicOn;
    }
}
