namespace NXDiagnostic.App.Services;

public enum DialogChoice { Cancel, Primary, Secondary }

/// <summary>What the driver logic needs from the running program.</summary>
public interface IAppHost
{
    Task<DialogChoice> AskAsync(string title, string body, string primary, string? secondary = null);

    Task InformAsync(string title, string body);

    /// <summary>Opens a new copy and closes this one. Does nothing if the user refuses administrator rights.</summary>
    void Restart(bool asAdministrator, params string[] args);

    /// <summary>Closes without asking.</summary>
    void Close();
}
