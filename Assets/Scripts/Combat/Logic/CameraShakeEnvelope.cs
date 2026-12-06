using System;

namespace EdenFall.Combat
{
    /// <summary>
    /// 鏡頭震動的強度包絡（純 C#，供 EditMode 測試）：每次觸發給「幅度＋持續秒數」，
    /// 強度隨時間線性衰減到 0；震動中再觸發時，取「剩餘強度」與「新強度」較大者，弱震不會蓋掉強震。
    /// </summary>
    public sealed class CameraShakeEnvelope
    {
        private float _amplitude;
        private float _duration;
        private float _elapsed;

        /// <summary>是否震動中。</summary>
        public bool IsActive => _elapsed < _duration && _amplitude > 0f;

        /// <summary>目前強度（世界單位位移上限）。</summary>
        public float CurrentAmplitude => IsActive ? _amplitude * (1f - _elapsed / _duration) : 0f;

        /// <summary>觸發一次震動。</summary>
        /// <param name="amplitude">最大位移（世界單位）。</param>
        /// <param name="duration">持續秒數。</param>
        public void Add(float amplitude, float duration)
        {
            if (amplitude <= 0f || duration <= 0f) return;
            if (amplitude < CurrentAmplitude) return;
            _amplitude = amplitude;
            _duration = duration;
            _elapsed = 0f;
        }

        /// <summary>推進時間，回傳推進後的強度。</summary>
        public float Tick(float deltaTime)
        {
            if (IsActive) _elapsed = Math.Min(_duration, _elapsed + Math.Max(0f, deltaTime));
            return CurrentAmplitude;
        }

        /// <summary>立即停止。</summary>
        public void Stop()
        {
            _amplitude = 0f;
            _duration = 0f;
            _elapsed = 0f;
        }
    }
}
