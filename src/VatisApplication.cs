namespace Loupedeck.VatisPlugin;

/// <summary>
/// The service requires a client application class. This plugin only talks to the vATIS
/// websocket and works whatever application has the focus, so it targets none.
/// </summary>
public class VatisApplication : ClientApplication
{
    protected override String GetProcessName() => "";

    protected override String GetBundleName() => "";
}
