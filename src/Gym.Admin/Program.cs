using Gym.Admin.Kiosk;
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
        if (RateReminderHost.IsRequested(args))
        {
            return RateReminderHost.Run(app, args);
        }

        // The staff attendance kiosk on the server PC, without a login (Start menu "TitanFit Attendance").
        return AttendanceKioskHost.IsRequested(args) ? AttendanceKioskHost.Run(app, args) : AppHost.Run(app, args, AdminApp.Definition);
    }
}
