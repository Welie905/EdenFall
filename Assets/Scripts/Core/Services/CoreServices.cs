using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 跨模組服務註冊表（四種允許的跨模組溝通管道之一）。
    /// Bootstrap 常駐物件於 <c>Awake()</c> 呼叫 <see cref="Register{T}"/>；
    /// 其他物件只能在 <c>Start()</c> 之後取用，或透過 <see cref="WhenReady"/> 等待初始化完成。
    /// </summary>
    public static class CoreServices
    {
        private static readonly Dictionary<Type, object> s_services = new Dictionary<Type, object>();
        private static readonly List<Action> s_readyCallbacks = new List<Action>();
        private static bool s_isReady;

        /// <summary>所有 Bootstrap 服務皆已註冊並完成初始化時為 true。</summary>
        public static bool IsReady => s_isReady;

        /// <summary>
        /// Domain Reload 關閉時，每次進入 Play 前清空所有 static 狀態。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_services.Clear();
            s_readyCallbacks.Clear();
            s_isReady = false;
        }

        /// <summary>以型別 <typeparamref name="T"/> 註冊服務實例；重複註冊會覆蓋並輸出警告。</summary>
        public static void Register<T>(T service) where T : class
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            Type key = typeof(T);
            if (s_services.TryGetValue(key, out object existing) && !ReferenceEquals(existing, service) && !IsDestroyed(existing))
            {
                Debug.LogWarning($"[CoreServices] {key.Name} 已被註冊，將以新實例覆蓋。");
            }
            s_services[key] = service;
        }

        /// <summary>取消註冊；只有目前註冊的正是 <paramref name="service"/> 時才會移除。</summary>
        public static void Unregister<T>(T service) where T : class
        {
            Type key = typeof(T);
            if (s_services.TryGetValue(key, out object existing) && ReferenceEquals(existing, service))
            {
                s_services.Remove(key);
            }
        }

        /// <summary>取得服務；找不到時丟出例外（代表呼叫時機錯誤或 Bootstrap 缺物件）。</summary>
        public static T Get<T>() where T : class
        {
            if (TryGet(out T service)) return service;
            throw new InvalidOperationException($"[CoreServices] 找不到服務 {typeof(T).Name}。請確認於 Start() 之後取用，且 Bootstrap 場景已配置該物件。");
        }

        /// <summary>嘗試取得服務；找不到或已被銷毀時回傳 false。</summary>
        public static bool TryGet<T>(out T service) where T : class
        {
            if (s_services.TryGetValue(typeof(T), out object obj) && !IsDestroyed(obj))
            {
                service = (T)obj;
                return true;
            }
            service = null;
            return false;
        }

        /// <summary>
        /// 初始化完成後執行 <paramref name="callback"/>；若已完成則立即執行。
        /// 場景物件存取跨場景單例時，用此方法避免直啟時序競態。
        /// </summary>
        public static void WhenReady(Action callback)
        {
            if (callback == null) return;
            if (s_isReady)
            {
                callback();
                return;
            }
            s_readyCallbacks.Add(callback);
        }

        /// <summary>由 <c>GameBootstrap</c> 在所有服務初始化完成後呼叫一次。</summary>
        internal static void MarkReady()
        {
            if (s_isReady) return;
            s_isReady = true;
            // 複製一份再執行，避免回呼內再呼叫 WhenReady 改動清單。
            Action[] pending = s_readyCallbacks.ToArray();
            s_readyCallbacks.Clear();
            foreach (Action callback in pending)
            {
                try
                {
                    callback();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }

        private static bool IsDestroyed(object obj)
        {
            // UnityEngine.Object 被 Destroy 後 C# 參考仍在，需用 Unity 的 == 判斷。
            return obj is UnityEngine.Object unityObj && unityObj == null;
        }
    }
}
