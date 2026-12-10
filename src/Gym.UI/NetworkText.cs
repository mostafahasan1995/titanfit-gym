namespace Gym.UI;

/// <summary>
/// Strings of the station network screens (H2 stage 2, docs/PLAN.md "Dynamic staff, lists and network (H2)"): the server
/// picker (LAN discovery), the login's search for a server that moved, the calm "reconnecting" state and the sync chip's
/// second line.
/// </summary>
public static class NetworkText
{
    // The server picker

    public static LocalText PickerTitle { get; } = new("Choose the server", "اختيار الخادم");

    public static LocalText PickerText { get; } = new(
        "The servers that answered on this network. Choose the gym's server: this PC remembers it and finds it again by itself after a router or PC restart.",
        "الخوادم التي أجابت على هذه الشبكة. اختر خادم النادي: يتذكره هذا الجهاز ويجده مجددًا تلقائيًا بعد إعادة تشغيل الراوتر أو الجهاز.");

    public static LocalText PickerFirstRunText { get; } = new(
        "Welcome. Choose the gym's server to connect this PC. It is the PC where the TitanFit server was installed.",
        "أهلًا بك. اختر خادم النادي لربط هذا الجهاز به، وهو الجهاز الذي ثُبّت عليه خادم النظام.");

    public static LocalText Searching { get; } = new("Searching the network…", "جارٍ البحث في الشبكة…");

    public static LocalText FoundOne { get; } = new("1 server found", "تم العثور على خادم واحد");

    public static LocalText FoundMany { get; } = new("Servers found: {0}", "الخوادم التي وُجدت: {0}");

    public static LocalText NoneTitle { get; } = new("No server found", "لم يُعثر على أي خادم");

    public static LocalText NoneText { get; } = new(
        "Check that the server PC is on and connected to the same network (Wi-Fi or cable), then search again. You can also type its address.",
        "تأكد من أن جهاز الخادم يعمل ومتصل بالشبكة نفسها (واي فاي أو كابل)، ثم ابحث مجددًا. ويمكنك أيضًا كتابة عنوانه.");

    public static LocalText SearchAgain { get; } = new("Search again", "ابحث مجددًا");

    public static LocalText TypeAddress { get; } = new("Type the address", "كتابة العنوان يدويًا");

    public static LocalText BackToList { get; } = new("Back to the list", "العودة إلى القائمة");

    public static LocalText ManualHint { get; } = new(
        "The address shown on the server PC (its IP address or name).",
        "العنوان الظاهر على جهاز الخادم (عنوان IP أو اسم الجهاز).");

    public static LocalText UseServer { get; } = new("Use this server", "استخدام هذا الخادم");

    public static LocalText ChooseOne { get; } = new("Choose a server from the list, or type its address.", "اختر خادمًا من القائمة أو اكتب عنوانه.");

    public static LocalText InUse { get; } = new("In use on this PC", "مستخدم على هذا الجهاز");

    public static LocalText Version { get; } = new("Version {0}", "الإصدار {0}");

    public static LocalText ServerChosen { get; } = new("This PC now uses the server {0}.", "يستخدم هذا الجهاز الآن الخادم {0}.");

    public static LocalText FindServer { get; } = new("Find the server", "البحث عن الخادم");

    public static LocalText FindServerHint { get; } = new(
        "Searches this network for the gym's server and lists what answers.",
        "يبحث في هذه الشبكة عن خادم النادي ويعرض الخوادم التي تجيب.");

    // The login screen

    public static LocalText LoginSearching { get; } = new(
        "The server did not answer. Looking for it on the network…",
        "لم يُجب الخادم. جارٍ البحث عنه في الشبكة…");

    public static LocalText LoginNotFound { get; } = new(
        "The server was not found on the network. You can still sign in and work on this PC: it keeps looking and sends everything when the server is back.",
        "لم يُعثر على الخادم في الشبكة. يمكنك تسجيل الدخول والعمل على هذا الجهاز: سيواصل البحث ويرسل كل شيء عند عودة الخادم.");

    public static LocalText LoginMoved { get; } = new(
        "The server answered at a new address ({0}). This PC uses it now.",
        "أجاب الخادم على عنوان جديد ({0}). يستخدمه هذا الجهاز الآن.");

    public static LocalText ChooseServer { get; } = new("Choose a server", "اختيار خادم");

    // The calm reconnecting state (the server stopped answering a moment ago)

    public static LocalText Reconnecting { get; } = new("Reconnecting…", "جارٍ إعادة الاتصال…");

    public static LocalText ReconnectingPending { get; } = new("Reconnecting · {0} waiting", "إعادة الاتصال · {0} بالانتظار");

    public static LocalText ReconnectingBanner { get; } = new(
        "Reconnecting to the server… Work goes on: every change is saved on this PC and sent when the server answers.",
        "جارٍ إعادة الاتصال بالخادم… العمل مستمر: كل تغيير يُحفظ على هذا الجهاز ويُرسل عندما يجيب الخادم.");

    // The second line of the sync chip

    public static LocalText ChipLastSync { get; } = new("Last sync {0}", "آخر مزامنة {0}");

    public static LocalText ChipSyncedAt { get; } = new("Synced {0}", "مزامنة {0}");

    public static LocalText ChipWaitingSince { get; } = new("Waiting since {0}", "بالانتظار منذ {0}");

    public static LocalText ChipTapHint { get; } = new("Tap to choose the server", "انقر لاختيار الخادم");

    // v0.8 part 4: the Management group of a station (the Admin pages work on the server's data)

    /// <summary>The sidebar group of the Admin pages a station login may open (Reception).</summary>
    public static LocalText Management { get; } = new("Management", "إدارة");

    public static LocalText NeedsServerTitle { get; } = new("Needs a connection to the server", "يحتاج اتصالًا بالخادم");

    public static LocalText NeedsServerText { get; } = new(
        "This page works on the server's data, and the server cannot be reached now. It comes back by itself when the connection returns; the rest of the work goes on on this PC.",
        "تعمل هذه الصفحة على بيانات الخادم، ولا يمكن الوصول إليه الآن. تعود وحدها عند عودة الاتصال، وباقي العمل مستمر على هذا الجهاز.");

    public static LocalText TryAgain { get; } = new("Try again", "إعادة المحاولة");
}
