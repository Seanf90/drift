namespace Drift;

public enum PowerAction
{
    Sleep,
    Hibernate,
    Shutdown,
}

public static class PowerActionText
{
    /// <summary>Label used in the UI and tooltip, e.g. "Sleep in 23 min".</summary>
    public static string Label(this PowerAction action) => action switch
    {
        PowerAction.Sleep => "Sleep",
        PowerAction.Hibernate => "Hibernate",
        PowerAction.Shutdown => "Shut down",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
    };
}
