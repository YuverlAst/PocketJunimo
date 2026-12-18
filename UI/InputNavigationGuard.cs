namespace PelicanPocket.UI;

/// <summary>
/// 手柄与键盘导航防抖/同帧去重护栏：
/// 星露谷在手柄模式下常于同一帧把方向键同时派发给 receiveGamePadButton 与 receiveKeyPress，
/// 该守卫可彻底防止“按一下跳两格”或“按一次 A 连续展开两级”。
/// </summary>
public sealed class InputNavigationGuard
{
    private int _lastNavTick = -1;
    private long _lastNavMs = -1000;
    private int _lastActionTick = -1;
    private long _lastActionMs = -1000;

    public int NavCooldownMs { get; }
    public int ActionCooldownMs { get; }

    public InputNavigationGuard(int navCooldownMs = 135, int actionCooldownMs = 160)
    {
        NavCooldownMs = navCooldownMs;
        ActionCooldownMs = actionCooldownMs;
    }

    public bool TryAcquireNavigation(int currentTick, long nowMs)
    {
        if (currentTick == _lastNavTick)
            return false;
        if (nowMs - _lastNavMs < NavCooldownMs)
            return false;

        _lastNavTick = currentTick;
        _lastNavMs = nowMs;
        return true;
    }

    public bool TryAcquireAction(int currentTick, long nowMs)
    {
        if (currentTick == _lastActionTick)
            return false;
        if (nowMs - _lastActionMs < ActionCooldownMs)
            return false;

        _lastActionTick = currentTick;
        _lastActionMs = nowMs;
        return true;
    }
}
