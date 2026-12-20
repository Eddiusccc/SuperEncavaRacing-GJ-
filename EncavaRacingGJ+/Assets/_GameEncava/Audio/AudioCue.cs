using UnityEngine;
using UnityEngine.Audio;

[CreateAssetMenu(fileName = "NewAudioCue", menuName = "Audio/SFX Cue")]
public class AudioCue : ScriptableObject
{
    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 1f;
    [Range(0.01f, 3f)] public float pitch = 1f;
    public bool loop;
    public AudioMixerGroup outputGroup;
}
