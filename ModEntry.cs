using StardewModdingAPI;

namespace PelicanPocket;

/// <summary>
/// PelicanPocket SMAPI Mod 入口骨架。
/// </summary>
public sealed class ModEntry : Mod
{
    public override void Entry(IModHelper helper)
    {
        this.Monitor.Log("PelicanPocket initialized (skeleton).", LogLevel.Info);
    }
}
