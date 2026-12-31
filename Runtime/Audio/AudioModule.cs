using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Resources;
using ShellGF.Runtime.Settings;
using UnityEngine;

namespace ShellGF.Runtime.Audio
{
    /// <summary>按枚举加载和缓存音频。音乐用 Play，短音效用 PlayOneShot，音源从预制体池中取得。</summary>
    public sealed class AudioModule : IFrameworkUpdateModule
    {
        private const int InitialPooledSources = 2;
        private const int MaxPooledSources = 24;
        private const int MaxActiveSounds = 20;
        private const int MaxSameIdConcurrentSounds = 3;
        private const int MusicPriority = 0;
        private const int DefaultSoundPriority = 128;
        private const float LoadAudioDataTimeoutSeconds = 5f;
#if UNITY_WEBGL && !UNITY_EDITOR
        // 浏览器 WebAudio 无默认母线限幅器；在每条音频独立混音系数基础上预留充足混音余量，确保 BGM + 多路 SFX 峰值之和不撞破 0 dBFS 硬削波。
        private const float MusicGainScale = 0.45f;
        private const float SoundGainScale = 0.60f;
#else
        private const float MusicGainScale = 1f;
        private const float SoundGainScale = 1f;
#endif
        private readonly IResourceLoader resources;
        private readonly SettingsModule settings;
        private readonly AudioRoot rootPrefab;
        private readonly AudioCatalog catalog;
        private readonly Transform parent;
        private readonly List<SoundPlayback> sounds = new List<SoundPlayback>();
        private readonly List<UniTaskCompletionSource> finishedSounds = new List<UniTaskCompletionSource>();
        private readonly Stack<AudioSource> pool = new Stack<AudioSource>();
        private readonly Dictionary<AudioKey, ResourceHandle<AudioClip>> clips = new Dictionary<AudioKey, ResourceHandle<AudioClip>>();
        private readonly Dictionary<AudioKey, AsyncLazy<AudioClip>> loading = new Dictionary<AudioKey, AsyncLazy<AudioClip>>();
        private AudioRoot root;
        private AudioSource music;
        private AudioKey musicId;
        private UserSettings volumes;
        private int musicRequest;
        private int pendingMusicRequest;
        private int soundRequest;
        private AsyncLazy sceneRelease;
        private bool shuttingDown;

        public bool IsInitialized { get; private set; }
        public int PlayingSoundCount => sounds.Count;
        public bool IsMusicPlaying => music != null && music.isPlaying;
        public bool IsMusicPaused { get; private set; }
        public int PendingOperationCount => loading.Count;
        public int PooledSourceCount => pool.Count;
        public int PreloadedClipCount => clips.Count;
        public int ConfiguredAudioCount => catalog.Entries.Length;

        public AudioModule(IResourceLoader resources, SettingsModule settings, AudioRoot rootPrefab, AudioCatalog catalog, Transform parent = null)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            this.settings = settings;
            this.rootPrefab = rootPrefab;
            this.catalog = catalog;
            this.parent = parent;
        }

        public UniTask InitializeAsync()
        {
            if (shuttingDown) throw new InvalidOperationException("音频模块已关闭，请创建新的实例。");
            if (IsInitialized) return UniTask.CompletedTask;
            root = UnityEngine.Object.Instantiate(rootPrefab, parent, false);
            root.name = rootPrefab.name;
            if (parent == null && Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(root.gameObject);
            volumes = settings.Current;
            settings.Changed += ApplyVolumes;
            // 先备好音乐和首个音效的音源，点击时不必首次实例化。
            for (int i = 0; i < InitialPooledSources; i++)
                pool.Push(UnityEngine.Object.Instantiate(root.SourcePrefab, root.PoolRoot, false));
            IsInitialized = true;
#if !UNITY_WEBGL || UNITY_EDITOR
            // 后台异步预热常用音频，绝不阻塞框架启动与首屏黑幕揭开；
            // WebGL 端延后至首次交互按需加载，规避移动 WebView 手势前 WebAudio 解码挂起/失败及首屏多余下载。
            foreach (var entry in catalog.Entries)
                if (entry.Preload) PreloadInBackgroundAsync(entry.Id).Forget();
#endif
            return UniTask.CompletedTask;
        }

        private async UniTaskVoid PreloadInBackgroundAsync(AudioKey id)
        {
            try
            {
                await PreloadAsync(id);
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[ShellGF] 后台预加载音频 {id} 失败（将在播放时按需重试）：{error.Message}");
            }
        }

        /// <summary>按需加载并缓存音频及其采样数据；同一标识的并发请求共享一次加载。</summary>
        public async UniTask PreloadAsync(AudioKey id)
        {
            await GetClipAsync(id);
        }

        private UniTask<AudioClip> GetClipAsync(AudioKey id)
        {
            if (sceneRelease != null || shuttingDown) return UniTask.FromResult<AudioClip>(null);
            if (!catalog.TryGetKey(id, out string key)) return UniTask.FromResult<AudioClip>(null);
            if (clips.TryGetValue(id, out var clip)) return UniTask.FromResult(clip.Value);
            if (loading.TryGetValue(id, out var task)) return task.Task;
            var request = new AsyncLazy<AudioClip>(() => LoadClipAsync(id, key));
            loading.Add(id, request);
            return request.Task;
        }

        private async UniTask<AudioClip> LoadClipAsync(AudioKey id, string key)
        {
            ResourceHandle<AudioClip> handle = null;
            try
            {
                handle = await resources.LoadHandleAsync<AudioClip>(key);
                if (shuttingDown) return null;
                var value = handle != null ? handle.Value : null;
                if (value == null) return null;
                if (value.loadState != AudioDataLoadState.Loaded)
                {
                    if (value.loadState == AudioDataLoadState.Unloaded)
                        value.LoadAudioData();
                    float deadline = Time.unscaledTime + LoadAudioDataTimeoutSeconds;
                    await UniTask.WaitUntil(() =>
                        shuttingDown || value == null || value.loadState != AudioDataLoadState.Loading || Time.unscaledTime >= deadline);
                    if (shuttingDown || value == null) return null;
                    if (value.loadState != AudioDataLoadState.Loaded)
                    {
                        Debug.LogWarning($"[ShellGF] 音频采样数据加载未就绪（{id}，状态={value.loadState}），已跳过本次加载以防阻断流程。");
                        return null;
                    }
                }
                if (shuttingDown) return null;
                if (clips.TryGetValue(id, out var existing))
                {
                    existing.Dispose();
                    clips[id] = handle;
                }
                else
                {
                    clips.Add(id, handle);
                }
                handle = null;
                return value;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[ShellGF] 音频 {id} 加载失败（已降级静音跳过）：{error.Message}");
                return null;
            }
            finally
            {
                handle?.Dispose();
                loading.Remove(id);
            }
        }

        /// <summary>立即播放已预加载的音效；每个音效使用独立音源，允许重叠并可统一调音量与音高，内置同 ID 与全局并发声道保护。</summary>
        public void PlaySound(AudioKey id, float pitch = 1f)
        {
            var source = StartSound(id, pitch, allowVoiceSteal: true);
            if (source != null) sounds.Add(new SoundPlayback(id, source, null));
        }

        private AudioSource StartSound(AudioKey id, float pitch = 1f, bool allowVoiceSteal = true)
        {
            if (!IsInitialized || sceneRelease != null || shuttingDown || !volumes.SoundEnabled || !catalog.TryGetKey(id, out _)) return null;
            if (!clips.TryGetValue(id, out var handle))
                throw new InvalidOperationException($"音频 {id} 尚未预加载，请先调用 PreloadAsync 或使用异步播放接口。");
            var clip = handle.Value;
            if (clip == null) return null;

            EnforceSoundConcurrencyLimits(id, allowVoiceSteal);

            var source = RentSource();
            source.priority = DefaultSoundPriority;
            source.volume = Mathf.Clamp01(GetSoundVolume(volumes) * catalog.GetVolume(id));
            source.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
            source.PlayOneShot(clip);
            return source;
        }

        private void EnforceSoundConcurrencyLimits(AudioKey id, bool allowVoiceSteal)
        {
            if (!allowVoiceSteal || sounds.Count == 0) return;

            // 1. 同一 AudioKey 并发上限：防止长尾音效反复叠加造成嘶嘶底噪/削波，超限时优先抢占最早的同 ID 非等待音源
            int sameIdCount = 0;
            int oldestSameIdIdx = -1;
            for (int i = 0; i < sounds.Count; i++)
            {
                if (sounds[i].Id != id) continue;
                sameIdCount++;
                if (oldestSameIdIdx < 0 && sounds[i].Completion == null) oldestSameIdIdx = i;
            }
            if (sameIdCount >= MaxSameIdConcurrentSounds && oldestSameIdIdx >= 0)
            {
                var stolen = sounds[oldestSameIdIdx];
                sounds.RemoveAt(oldestSameIdIdx);
                ReturnSource(stolen.Source);
            }

            // 2. 全局最大并发音效数上限：保护 Unity 32 声道混音器与高优先级 BGM 不被挤哑
            while (sounds.Count >= MaxActiveSounds)
            {
                int stealIdx = -1;
                for (int i = 0; i < sounds.Count; i++)
                {
                    if (sounds[i].Completion == null) { stealIdx = i; break; }
                }
                if (stealIdx < 0) break;
                var stolen = sounds[stealIdx];
                sounds.RemoveAt(stealIdx);
                ReturnSource(stolen.Source);
            }
        }

        public async UniTask PlaySoundAsync(AudioKey id, float pitch = 1f)
        {
            int request = soundRequest;
            if (await GetClipAsync(id) == null) return;
            if (IsInitialized && sceneRelease == null && !shuttingDown && request == soundRequest && clips.ContainsKey(id))
                PlaySound(id, pitch);
        }

        /// <summary>等待本次音效自然结束；禁用音效或模块未就绪时立即完成，主动停止时取消等待。</summary>
        public async UniTask PlaySoundToEndAsync(AudioKey id)
        {
            if (!IsInitialized || sceneRelease != null || shuttingDown || volumes == null || !volumes.SoundEnabled) return;
            int request = soundRequest;
            if (await GetClipAsync(id) == null) return;
            if (!IsInitialized || sceneRelease != null || shuttingDown || request != soundRequest || !clips.ContainsKey(id))
                throw new OperationCanceledException();
            var source = StartSound(id, 1f, allowVoiceSteal: true);
            if (source == null) return;
            var completion = new UniTaskCompletionSource();
            sounds.Add(new SoundPlayback(id, source, completion));
            await completion.Task;
        }

        /// <summary>立即播放已预加载的背景音乐，默认循环；替换音乐时归还旧音源，固定最高声道优先级防止被 SFX 抢占。</summary>
        public void PlayMusic(AudioKey id, bool loop = true)
        {
            if (!IsInitialized || sceneRelease != null || shuttingDown || !catalog.TryGetKey(id, out _)) return;
            if (!clips.TryGetValue(id, out var handle))
                throw new InvalidOperationException($"音频 {id} 尚未预加载，请先调用 PreloadAsync 或使用异步播放接口。");
            var clip = handle.Value;
            if (clip == null) return;
            StopMusic();
            music = RentSource();
            musicId = id;
            music.priority = MusicPriority;
            music.clip = clip;
            music.loop = loop;
            music.volume = Mathf.Clamp01(GetMusicVolume(volumes) * catalog.GetVolume(id));
            music.mute = !volumes.MusicEnabled;
            music.Play();
        }

        public async UniTask PlayMusicAsync(AudioKey id, bool loop = true)
        {
            int request = ++musicRequest;
            pendingMusicRequest = request;
            try
            {
                if (await GetClipAsync(id) == null) return;
                // 切歌或停止后，旧的加载结果仅保留缓存，不再反过来播放。
                if (IsInitialized && sceneRelease == null && !shuttingDown && request == musicRequest && clips.ContainsKey(id))
                {
                    bool shouldPause = IsMusicPaused;
                    PlayMusic(id, loop);
                    if (shouldPause) PauseMusic();
                }
            }
            finally
            {
                if (pendingMusicRequest == request) pendingMusicRequest = 0;
            }
        }

        public bool IsPreloaded(AudioKey id) => clips.ContainsKey(id);

        /// <summary>暂停正在播放或正在异步加载的背景音乐并保留位置；本次确实暂停时返回 true。</summary>
        public bool PauseMusic()
        {
            if (IsMusicPlaying)
            {
                IsMusicPaused = true;
                music.Pause();
                return true;
            }
            if (!IsMusicPaused && pendingMusicRequest > 0 && pendingMusicRequest == musicRequest)
            {
                IsMusicPaused = true;
                return true;
            }
            return false;
        }

        /// <summary>从暂停位置继续播放；已停止或替换的音乐不会被重新启动。</summary>
        public void ResumeMusic()
        {
            if (!IsMusicPaused) return;
            IsMusicPaused = false;
            if (music == null) return;
            music.UnPause();
            if (!music.isPlaying && music.clip != null)
            {
                float resumeTime = music.time;
                music.Play();
                if (resumeTime > 0f && resumeTime < music.clip.length)
                    music.time = resumeTime;
            }
        }

        public void StopMusic()
        {
            musicRequest++;
            pendingMusicRequest = 0;
            ReturnSource(music);
            music = null;
            musicId = AudioKey.None;
            IsMusicPaused = false;
        }

        public void StopSounds()
        {
            soundRequest++;
            var stopped = sounds.ToArray();
            sounds.Clear();
            foreach (var sound in stopped)
            {
                ReturnSource(sound.Source);
                sound.Completion?.TrySetCanceled();
            }
        }

        /// <summary>转场时停止播放，等待已提交加载，再释放随场景音频；保留常驻音频和音源池。</summary>
        public UniTask ReleaseSceneResourcesAsync()
        {
            if (sceneRelease != null) return sceneRelease.Task;
            sceneRelease = new AsyncLazy(ReleaseSceneResourcesCoreAsync);
            return sceneRelease.Task;
        }

        private async UniTask ReleaseSceneResourcesCoreAsync()
        {
            try
            {
                StopMusic();
                StopSounds();
                // 清理期间不接收新播放；旧播放请求已失效，加载结果到齐后统一释放。
                if (loading.Count > 0) await UniTask.WaitUntil(() => loading.Count == 0);
                foreach (var entry in catalog.Entries)
                {
                    if (entry.Lifetime != ResourceLifetime.Scene || !clips.TryGetValue(entry.Id, out var clip)) continue;
                    clips.Remove(entry.Id);
                    clip.Dispose();
                }
            }
            finally { sceneRelease = null; }
        }

        /// <summary>框架统一更新：检查播放结束并归还音源，暂停的音乐保留播放位置。</summary>
        public void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (AudioListener.pause) return;
            // Pause 也会令 isPlaying 为 false，暂停期间保留音源和播放位置；循环 BGM 不因短暂未播态被误停。
            if (music != null && !IsMusicPaused && !music.loop && !music.isPlaying) StopMusic();
            for (int i = sounds.Count - 1; i >= 0; i--)
            {
                var sound = sounds[i];
                var source = sound.Source;
                if (source != null && source.isPlaying) continue;
                sounds.RemoveAt(i);
                ReturnSource(source);
                if (sound.Completion != null) finishedSounds.Add(sound.Completion);
            }
            // 先更新列表，再唤醒等待本次音效结束的业务。
            try
            {
                foreach (var completion in finishedSounds) completion.TrySetResult();
            }
            finally { finishedSounds.Clear(); }
        }

        private AudioSource RentSource()
        {
            var source = pool.Count > 0 ? pool.Pop() : UnityEngine.Object.Instantiate(root.SourcePrefab, root.transform, false);
            source.transform.SetParent(root.transform, false);
            source.loop = false;
            source.clip = null;
            source.mute = false;
            source.pitch = 1f;
            source.priority = DefaultSoundPriority;
            return source;
        }

        private void ReturnSource(AudioSource source)
        {
            if (source == null) return;
            source.Stop();
            source.clip = null;
            if (!shuttingDown && pool.Count < MaxPooledSources)
            {
                source.transform.SetParent(root.PoolRoot, false);
                pool.Push(source);
            }
            else DestroyObject(source.gameObject);
        }

        private void ApplyVolumes(UserSettings values)
        {
            volumes = values;
            if (music != null)
            {
                music.volume = Mathf.Clamp01(GetMusicVolume(values) * catalog.GetVolume(musicId));
                music.mute = !values.MusicEnabled;
            }
            foreach (var sound in sounds)
            {
                if (sound.Source == null) continue;
                sound.Source.volume = Mathf.Clamp01(GetSoundVolume(values) * catalog.GetVolume(sound.Id));
                sound.Source.mute = !values.SoundEnabled;
            }
        }

        private static float GetMusicVolume(UserSettings values) => values.MasterVolume * values.MusicVolume * MusicGainScale;
        private static float GetSoundVolume(UserSettings values) => values.MasterVolume * values.SoundVolume * SoundGainScale;

        public UniTask ShutdownAsync()
        {
            if (shuttingDown) return UniTask.CompletedTask;
            shuttingDown = true;
            IsInitialized = false;
            settings.Changed -= ApplyVolumes;
            StopMusic();
            StopSounds();
            foreach (var clip in clips.Values) clip.Dispose();
            clips.Clear();
            pool.Clear();
            if (root != null) DestroyObject(root.gameObject);
            root = null;
            return UniTask.CompletedTask;
        }

        private static void DestroyObject(GameObject value)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(value);
            else UnityEngine.Object.DestroyImmediate(value);
        }

        private readonly struct SoundPlayback
        {
            public readonly AudioKey Id;
            public readonly AudioSource Source;
            public readonly UniTaskCompletionSource Completion;

            public SoundPlayback(AudioKey id, AudioSource source, UniTaskCompletionSource completion)
            {
                Id = id;
                Source = source;
                Completion = completion;
            }
        }
    }
}
