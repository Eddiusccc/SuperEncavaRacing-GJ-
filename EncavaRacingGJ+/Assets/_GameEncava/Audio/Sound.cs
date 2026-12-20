using System;
using UnityEngine;
using UnityEngine.Audio;

[Serializable]
public class Sound
{
    public string name;
    public AudioClip clip;
    [HideInInspector] public AudioSource source;
    [Range(0f,1f)] public float volume =1f;
    [Range(0.01f, 3f)] public float pitch = 1f;
    public bool isLoop = false;
    public bool isPlayAwake = false;
    public AudioMixerGroup  outputGroup; // se asigna en inspetor

    [Space(10f)]
    public string author;
    public string songName;
}