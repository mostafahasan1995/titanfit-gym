using Gym.Admin.Reminder;
using Gym.UI;

namespace Gym.Admin;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var app = new App();
        app.InitializeComponent();

        // The daily exchange rate reminder (started at logon by the Server setup): no main window.
        return RateReminderHost.IsRequested(args) ? RateReminderHost.Run(app, args) : AppHost.Run(app, args, AdminApp.Definition);
    }
}
