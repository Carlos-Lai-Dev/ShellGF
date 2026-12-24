using System;
using System.Collections.Generic;
using System.Reflection;
using Cysharp.Threading.Tasks;
using UnityEngine;
#if DOTWEEN
using DG.Tweening;
#endif

namespace ShellGF.Runtime.UI
{
    /// <summary>面板和按钮共用的可选 DOTween 适配：自动接收完成/中断通知并管理本次播放。</summary>
    public sealed class UITweenPlayback : IDisposable
    {
        /// <summary>直接播放可选 DOTween Animation 并等待自然完成；缺少动画时直接返回。</summary>
        public static async UniTask PlayAsync(Component animation, Transform target = null)
        {
            if (animation == null) return;
            var completion = new UniTaskCompletionSource();
            using (var playback = Create(animation, () => completion.TrySetResult(), () => completion.TrySetCanceled(), target))
            {
                if (playback == null) return;
                playback.Play();
                await completion.Task;
            }
        }

#if DOTWEEN
        private sealed class UITweenBinding
        {
            public MethodInfo Create;
            public FieldInfo Tween, Active, Valid, Target, TargetGO, TargetIsSelf, TweenTargetIsTargetGO, AutoGenerate, AutoPlay, Independent, Loops;
        }

        private static readonly Dictionary<Type, UITweenBinding> bindings = new Dictionary<Type, UITweenBinding>();
        // DOTween Animation 保持可选反射接入；常量只装箱一次，创建调用复用不修改的参数数组。
        private static readonly object enabledValue = true;
        private static readonly object disabledValue = false;
        private static readonly object[] createArguments = { enabledValue, disabledValue };
        private readonly Tween tween;
        private readonly TweenCallback previousComplete, previousKill;
        private readonly TweenCallback completeHandler, killHandler;
        private readonly Action completed, interrupted;
        private bool disposed;
        private bool killed;

        private UITweenPlayback(Tween tween, Action completed, Action interrupted)
        {
            this.tween = tween;
            this.completed = completed;
            this.interrupted = interrupted;
            previousComplete = tween.onComplete;
            previousKill = tween.onKill;
            completeHandler = () => { previousComplete?.Invoke(); Finish(false); };
            killHandler = () => { killed = true; previousKill?.Invoke(); Finish(true); };
            tween.onComplete = completeHandler;
            tween.onKill = killHandler;
            // 以本次播放对象为 ID，释放时只处理自己创建的 Tween。
            tween.SetId(this);
        }

        private static UITweenBinding GetBinding(Component animation)
        {
            if (animation == null) return null;
            var type = animation.GetType();
            if (bindings.TryGetValue(type, out var known)) return known;
            bool supported = false;
            for (var current = type; current != null; current = current.BaseType)
                if (current.FullName == "DG.Tweening.DOTweenAnimation") { supported = true; break; }
            UITweenBinding value = null;
            if (supported)
                value = new UITweenBinding
                {
                    Create = type.GetMethod("CreateTween", new[] { typeof(bool), typeof(bool) }),
                    Tween = type.GetField("tween"), Active = type.GetField("isActive"), Valid = type.GetField("isValid"),
                    Target = type.GetField("target"), AutoGenerate = type.GetField("autoGenerate"), AutoPlay = type.GetField("autoPlay"),
                    TargetGO = type.GetField("targetGO"), TargetIsSelf = type.GetField("targetIsSelf"),
                    TweenTargetIsTargetGO = type.GetField("tweenTargetIsTargetGO"),
                    Independent = type.GetField("isIndependentUpdate"), Loops = type.GetField("loops")
                };
            if (value != null && (value.Create == null || value.Tween == null)) value = null;
            bindings[type] = value;
            return value;
        }

        public static bool IsAvailable(Component animation)
        {
            var binding = GetBinding(animation);
            if (binding == null || animation is Behaviour behaviour && !behaviour.enabled) return false;
            if (binding.Active?.GetValue(animation) is bool active && !active) return false;
            if (binding.Valid?.GetValue(animation) is bool valid && !valid) return false;
            return binding.Target?.GetValue(animation) is UnityEngine.Object target && target != null;
        }

        public static void Prepare(Component animation)
        {
            var binding = GetBinding(animation);
            if (binding == null) return;
            // 在界面激活前接管启动，防止两个组件在 Awake 中同时自动播放。
            binding.AutoGenerate?.SetValue(animation, disabledValue);
            binding.AutoPlay?.SetValue(animation, disabledValue);
            binding.Independent?.SetValue(animation, enabledValue);
        }

        public static UITweenPlayback Create(Component animation, Action completed, Action interrupted, Transform target = null)
        {
            if (!IsAvailable(animation)) return null;
            var binding = GetBinding(animation);
            if (binding.Loops?.GetValue(animation) is int loops && loops < 0)
            {
                Debug.LogWarning("[ShellGF UI] 等待完成的 UI 动画需要有限循环；本次已跳过无限循环动画。", animation);
                return null;
            }
            Prepare(animation);
            Component configuredTarget = null;
            Component resolvedTarget = null;
            object configuredGO = null, configuredSelf = null, configuredTweenTarget = null, configuredTween = null;
            if (target != null)
            {
                if (binding.Target == null || binding.TargetGO == null ||
                    binding.TargetIsSelf == null || binding.TweenTargetIsTargetGO == null)
                    return null;
                configuredTarget = binding.Target.GetValue(animation) as Component;
                if (configuredTarget == null) return null;
                resolvedTarget = target.GetComponent(configuredTarget.GetType());
                if (resolvedTarget == null) return null;
                configuredGO = binding.TargetGO.GetValue(animation);
                configuredSelf = binding.TargetIsSelf.GetValue(animation);
                configuredTweenTarget = binding.TweenTargetIsTargetGO.GetValue(animation);
                configuredTween = binding.Tween.GetValue(animation);
            }
            Tween tween;
            try
            {
                if (target != null)
                {
                    // 仅在创建 Tween 时替换目标；组件的动画类型、曲线与数值仍来自模板。
                    binding.Target.SetValue(animation, resolvedTarget);
                    binding.TargetGO.SetValue(animation, target.gameObject);
                    binding.TargetIsSelf.SetValue(animation, disabledValue);
                    binding.TweenTargetIsTargetGO.SetValue(animation, enabledValue);
                    // 模板只提供配置，每次创建独立 Tween，不能让 CreateTween 停掉其他目标的播放。
                    binding.Tween.SetValue(animation, null);
                }
                binding.Create.Invoke(animation, createArguments);
                tween = binding.Tween.GetValue(animation) as Tween;
            }
            finally
            {
                if (target != null)
                {
                    binding.Target.SetValue(animation, configuredTarget);
                    binding.TargetGO.SetValue(animation, configuredGO);
                    binding.TargetIsSelf.SetValue(animation, configuredSelf);
                    binding.TweenTargetIsTargetGO.SetValue(animation, configuredTweenTarget);
                    binding.Tween.SetValue(animation, configuredTween);
                }
            }
            if (tween == null || !tween.active) return null;
            tween.ForceInit();
            return new UITweenPlayback(tween, completed, interrupted);
        }

        public void Play() { if (!disposed && tween.active) tween.Play(); }

        private void Finish(bool wasInterrupted)
        {
            if (disposed) return;
            if (wasInterrupted) interrupted?.Invoke();
            else completed?.Invoke();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            // 保留用户自己的回调，摘除框架监听，避免清理引发第二次完成通知。
            tween.onComplete -= completeHandler;
            tween.onComplete += previousComplete;
            tween.onKill -= killHandler;
            tween.onKill += previousKill;
            if (!killed) DOTween.Kill(this, false);
        }
#else
        public static bool IsAvailable(Component animation) => false;
        public static void Prepare(Component animation) { }
        public static UITweenPlayback Create(Component animation, Action completed, Action interrupted, Transform target = null) => null;
        public void Play() { }
        public void Dispose() { }
#endif
    }
}
