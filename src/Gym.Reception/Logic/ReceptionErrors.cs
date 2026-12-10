using System.Net.Http;
using System.Windows.Media;
using Gym.Client;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Reception.Logic;

/// <summary>Server errors of the reception screens in the staff's words (falls back to <see cref="ErrorText"/>).</summary>
public static class ReceptionErrors
{
    public static string Describe(Exception error, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error is GymApiException { Code: { } code } && Text(code) is { } text ? text.For(language) : ErrorText.Describe(error, language);
    }

    /// <summary>A red toast (nothing for an expired login: the shell goes back to the login).</summary>
    public static void Show(PageContext context, Exception error)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(error);
        if (!ErrorText.IsSessionExpired(error))
        {
            context.Ui.Toast(Describe(error, context.Language), ToastKind.Error);
        }
    }

    private static LocalText? Text(string code) => code switch
    {
        "trainer_has_clients" => ReceptionText.ErrorTrainerHasClients,
        "cannot_link_self" => ReceptionText.ErrorCannotLinkSelf,
        "client_not_linked" => ReceptionText.ErrorClientNotLinked,
        "photo_too_large" => ReceptionText.ErrorPhotoTooLarge,
        "unsupported_photo_type" or "invalid_photo" => ReceptionText.ErrorPhotoInvalid,
        "plan_not_found" or "plan_inactive" => ReceptionText.ErrorPlanGone,
        "member_not_found" => ReceptionText.ErrorMemberGone,
        "not_allowed" => ReceptionHrText.ErrorNotAllowed,
        "invalid_template" => ReceptionHrText.ErrorInvalidTemplate,
        _ => null,
    };
}
