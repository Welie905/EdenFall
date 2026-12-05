using System.Collections;
using UnityEngine;

namespace EdenFall.Core
{
    /// <summary>
    /// 3D 玩家在 Core 端的抽象（由 Exploration 的玩家控制器實作並註冊至 CoreServices），
    /// 讓場景流程與存檔不必引用 Exploration 模組。
    /// </summary>
    public interface IPlayerAvatar
    {
        /// <summary>目前世界座標。</summary>
        Vector3 Position { get; }

        /// <summary>目前 Y 軸朝向（度）。</summary>
        float Yaw { get; }

        /// <summary>停止剛體速度並瞬移到指定位置與朝向（含鏡頭瞬移通知）。</summary>
        void WarpTo(Vector3 position, float yaw);

        /// <summary>
        /// 停放／恢復：停放時停用控制、剛體轉 isKinematic、隱藏 Visuals（Title、Ending 使用），
        /// 不 SetActive(false) 整個 Root。
        /// </summary>
        void SetParked(bool parked);
    }

    /// <summary>
    /// 出生點在 Core 端的抽象（由 Exploration 的 SpawnPoint 實作），
    /// 供 SceneFlowController 在新場景中以 GetComponentsInChildren 尋找。
    /// </summary>
    public interface ISpawnPoint
    {
        /// <summary>出生點 ID（同場景內唯一）。</summary>
        string SpawnId { get; }

        /// <summary>是否為場景預設出生點（每個探索場景恰好一個）。</summary>
        bool IsDefault { get; }

        /// <summary>出生位置。</summary>
        Vector3 Position { get; }

        /// <summary>出生朝向（度）。</summary>
        float Yaw { get; }
    }

    /// <summary>
    /// 畫面淡入淡出（由 UI 的 ScreenFader 實作並註冊）。使用 unscaled 時間。
    /// </summary>
    public interface IScreenFader
    {
        /// <summary>淡出到全黑。</summary>
        IEnumerator FadeOut();

        /// <summary>從全黑淡入。</summary>
        IEnumerator FadeIn();
    }

    /// <summary>
    /// 戰敗過場（由 UI 的 DefeatOverlay 實作並註冊）：顯示「戰敗重整中」約 1～1.5 秒。使用 unscaled 時間。
    /// </summary>
    public interface IDefeatOverlay
    {
        /// <summary>播放戰敗過場（顯示到結束後收起）。</summary>
        IEnumerator Play();
    }

    /// <summary>
    /// 通關結算畫面（由 UI 的 EndingScreenController 實作並註冊至 CoreServices；docs/00 §3 第 6 點）。
    /// 最終戰（<see cref="BattleContext.IsFinalBattle"/>）勝利時，SceneFlowController 依序：卸載戰場 → 發布
    /// <see cref="BattleEvents.BattleEnded"/>（Victory）→ 停放 3D 玩家 → 狀態切 <see cref="GameState.Ending"/> → 呼叫 <see cref="Show"/> → 淡入。
    /// 全程不寫存檔。玩家確認後由實作呼叫 <see cref="SceneFlowController.ReturnToTitle"/>（Ending 狀態下可用）。
    /// 尚未註冊實作時，SceneFlowController 會在數秒後自動返回標題（防卡死）。
    /// </summary>
    public interface IEndingScreen
    {
        /// <summary>顯示結算畫面；<paramref name="finalBattle"/> 為剛結束的最終戰載體（結算後已不在 BattleSession 中）。</summary>
        void Show(BattleContext finalBattle);
    }
}
