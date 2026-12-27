using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace HK_AscendantsGrip.Core {
// Plays the three hornet_piton one-shot clips from Silksong's
// Tool_wall_cling_effect audio table with the same clip selection, pitch and
// volume ranges.
internal static class WallClingSound {
  private static readonly string[] ResourceNames = {
    "HK_AscendantsGrip.Data.hornet_piton_01.wav",
    "HK_AscendantsGrip.Data.hornet_piton_02.wav",
    "HK_AscendantsGrip.Data.hornet_piton_03.wav",
  };
  private const float MinPitch = 0.9f;
  private const float MaxPitch = 1.1f;
  private const float MinVolume = 0.9f;
  private const float MaxVolume = 1f;
  private static readonly MethodInfo SetDataMethod =
      typeof(AudioClip).GetMethod("SetData",
                                  new[] { typeof(float[]), typeof(int) });

  private static AudioClip[] _clips;
  private static AudioSource _source;
  private static GameObject _host;
  private static bool _ready;

  // Load the clips and create the AudioSource before the first wall cling, and
  // route it through the same Actors mixer group as the hero audio so HK's
  // Master and Sound volume settings apply.
  internal static void Prepare(HeroController hero) {
    if (_ready) {
      return;
    }
    AudioClip[] clips = GetClips();
    if (clips.Length == 0) {
      _ready = true;
      return;
    }
    AudioSource source = GetSource();
    if (source.outputAudioMixerGroup == null) {
      HeroAudioController audio = hero.GetComponent<HeroAudioController>();
      if (audio != null) {
        AudioSource template = audio.wallslide;
        if (template == null) {
          template = audio.jump;
        }
        if (template == null) {
          template = audio.softLanding;
        }
        if (template != null) {
          source.outputAudioMixerGroup = template.outputAudioMixerGroup;
        }
      }
    }
    if (source.outputAudioMixerGroup != null) {
      source.PlayOneShot(clips[0], 0f);
      _ready = true;
    }
  }

  internal static void Play() {
    AudioClip[] clips = GetClips();
    if (clips.Length == 0) {
      return;
    }
    AudioSource source = GetSource();
    AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
    source.pitch = UnityEngine.Random.Range(MinPitch, MaxPitch);
    source.volume = UnityEngine.Random.Range(MinVolume, MaxVolume);
    source.PlayOneShot(clip);
  }

  internal static void Shutdown() {
    if (_host != null) {
      UnityEngine.Object.Destroy(_host);
    }
    if (_clips != null) {
      for (int i = 0; i < _clips.Length; i++) {
        if (_clips[i] != null) {
          UnityEngine.Object.Destroy(_clips[i]);
        }
      }
    }
    _host = null;
    _source = null;
    _clips = null;
    _ready = false;
  }

  private static AudioClip[] GetClips() {
    if (_clips != null) {
      return _clips;
    }
    AudioClip[] loaded = new AudioClip[ResourceNames.Length];
    int count = 0;
    Assembly assembly = Assembly.GetExecutingAssembly();
    for (int i = 0; i < ResourceNames.Length; i++) {
      AudioClip clip = LoadClip(assembly, ResourceNames[i]);
      if (clip != null) {
        loaded[count++] = clip;
      }
    }
    if (count != loaded.Length) {
      Array.Resize(ref loaded, count);
    }
    _clips = loaded;
    return _clips;
  }

  private static AudioClip LoadClip(Assembly assembly, string resourceName) {
    try {
      using (Stream stream = assembly.GetManifestResourceStream(resourceName)) {
        if (stream == null) {
          return null;
        }
        using (MemoryStream memory = new MemoryStream()) {
          stream.CopyTo(memory);
          return CreateClip(resourceName, memory.ToArray());
        }
      }
    } catch (Exception ex) {
      Plugin.Log?.LogWarning("Failed to load wall cling clip " + resourceName +
                             ": " + ex.Message);
      return null;
    }
  }

  private static AudioClip CreateClip(string resourceName, byte[] wav) {
    if (wav.Length < 12 || wav[0] != (byte)'R' || wav[1] != (byte)'I' ||
        wav[2] != (byte)'F' || wav[3] != (byte)'F' || wav[8] != (byte)'W' ||
        wav[9] != (byte)'A' || wav[10] != (byte)'V' || wav[11] != (byte)'E') {
      return null;
    }

    int format = 0;
    int channels = 0;
    int sampleRate = 0;
    int bitsPerSample = 0;
    int dataOffset = -1;
    int dataSize = 0;
    int position = 12;
    while (position + 8 <= wav.Length) {
      int chunkSize = BitConverter.ToInt32(wav, position + 4);
      if (chunkSize < 0) {
        return null;
      }
      int body = position + 8;
      if (wav[position] == (byte)'f' && wav[position + 1] == (byte)'m' &&
          wav[position + 2] == (byte)'t' && wav[position + 3] == (byte)' ' &&
          chunkSize >= 16 && body + 16 <= wav.Length) {
        format = BitConverter.ToInt16(wav, body);
        channels = BitConverter.ToInt16(wav, body + 2);
        sampleRate = BitConverter.ToInt32(wav, body + 4);
        bitsPerSample = BitConverter.ToInt16(wav, body + 14);
      } else if (wav[position] == (byte)'d' && wav[position + 1] == (byte)'a' &&
                 wav[position + 2] == (byte)'t' &&
                 wav[position + 3] == (byte)'a') {
        dataOffset = body;
        dataSize = Math.Min(chunkSize, wav.Length - body);
        break;
      }
      long nextPosition = (long)body + chunkSize + (chunkSize & 1);
      if (nextPosition <= position) {
        return null;
      }
      if (nextPosition > wav.Length) {
        break;
      }
      position = (int)nextPosition;
    }

    if (format != 1 || bitsPerSample != 16 || channels < 1 || sampleRate < 1 ||
        dataOffset < 0) {
      return null;
    }
    int bytesPerFrame = channels * 2;
    int frames = dataSize / bytesPerFrame;
    if (frames <= 0) {
      return null;
    }
    int sampleCount = frames * channels;
    float[] samples = new float[sampleCount];
    for (int i = 0; i < sampleCount; i++) {
      short sample = BitConverter.ToInt16(wav, dataOffset + i * 2);
      samples[i] = sample / 32768f;
    }
    AudioClip clip =
        AudioClip.Create(Path.GetFileNameWithoutExtension(resourceName), frames,
                         channels, sampleRate, false);
    if (clip == null) {
      return null;
    }
    if (SetDataMethod == null) {
      UnityEngine.Object.Destroy(clip);
      return null;
    }
    try {
      object result = SetDataMethod.Invoke(clip, new object[] { samples, 0 });
      if (result is bool && !(bool)result) {
        UnityEngine.Object.Destroy(clip);
        return null;
      }
    } catch {
      UnityEngine.Object.Destroy(clip);
      throw;
    }
    return clip;
  }

  private static AudioSource GetSource() {
    if (_source != null) {
      return _source;
    }
    _host = new GameObject("HK_AscendantsGripAudio");
    UnityEngine.Object.DontDestroyOnLoad(_host);
    AudioSource source = _host.AddComponent<AudioSource>();
    source.playOnAwake = false;
    source.loop = false;
    source.spatialBlend = 0f;
    source.volume = 1f;
    source.pitch = 1f;
    _source = source;
    return _source;
  }
}
}
