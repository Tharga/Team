namespace Tharga.Team;

/// <summary>The keys and English defaults of the text notice mail carries around the notices themselves.</summary>
/// <remarks>Resolved through <see cref="ITextResolver"/>, and listed among the toolkit's text keys in <c>Tharga.Team.Blazor</c>.</remarks>
public static class UserNoticeTexts
{
    /// <summary>The key of <see cref="Open"/>.</summary>
    public const string OpenKey = "team.userNotice.mail.open";

    /// <summary>The link under a single notice that opens the thing it is about.</summary>
    public const string Open = "Open";

    /// <summary>The key of <see cref="SeveralSubject"/>.</summary>
    public const string SeveralSubjectKey = "team.userNotice.mail.severalSubject";

    /// <summary>The subject of one mail carrying several of the same notice; <c>{0}</c> is the notice's name and <c>{1}</c> how many.</summary>
    public const string SeveralSubject = "{0} ({1})";

    /// <summary>The key of <see cref="DigestSubject"/>.</summary>
    public const string DigestSubjectKey = "team.userNotice.mail.digestSubject";

    /// <summary>The subject of the daily summary; <c>{0}</c> is how many notices it lists.</summary>
    public const string DigestSubject = "Your daily summary ({0})";

    /// <summary>The key of <see cref="DigestIntro"/>.</summary>
    public const string DigestIntroKey = "team.userNotice.mail.digestIntro";

    /// <summary>The sentence opening the daily summary.</summary>
    public const string DigestIntro = "This is what happened since your last summary.";

    /// <summary>The key of <see cref="FooterReason"/>.</summary>
    public const string FooterReasonKey = "team.userNotice.mail.footerReason";

    /// <summary>Why a mail about one notice came; <c>{0}</c> is the notice's name.</summary>
    public const string FooterReason = "You are receiving this because {0} is turned on in your notice settings.";

    /// <summary>The key of <see cref="DigestReason"/>.</summary>
    public const string DigestReasonKey = "team.userNotice.mail.digestReason";

    /// <summary>Why the daily summary came.</summary>
    public const string DigestReason = "You are receiving this summary because the notices in it are turned on in your notice settings.";

    /// <summary>The key of <see cref="TurnOff"/>.</summary>
    public const string TurnOffKey = "team.userNotice.mail.turnOff";

    /// <summary>The link that turns a notice off: in the footer of a mail about one notice, and under each notice in the daily summary.</summary>
    public const string TurnOff = "Turn off this notice";

    /// <summary>The key of <see cref="Settings"/>.</summary>
    public const string SettingsKey = "team.userNotice.settings";

    /// <summary>The link to where a user chooses their notices, in a notice mail's footer and on the page a turn-off link opens.</summary>
    public const string Settings = "Change your notice settings";

    /// <summary>The key of <see cref="PageQuestion"/>.</summary>
    public const string PageQuestionKey = "team.userNotice.unsubscribe.question";

    /// <summary>The heading of the page a turn-off link opens; <c>{0}</c> is the notice's name.</summary>
    public const string PageQuestion = "Stop mail about {0}?";

    /// <summary>The key of <see cref="PageOnlyThis"/>.</summary>
    public const string PageOnlyThisKey = "team.userNotice.unsubscribe.onlyThis";

    /// <summary>What turning the notice off leaves alone; <c>{0}</c> is the product or sender's name.</summary>
    public const string PageOnlyThis = "This only turns off this notice. Your other notices, and other mail from {0}, are not affected.";

    /// <summary>The key of <see cref="PageStop"/>.</summary>
    public const string PageStopKey = "team.userNotice.unsubscribe.stop";

    /// <summary>The button that turns the notice off; <c>{0}</c> is the notice's name.</summary>
    public const string PageStop = "Stop mail about {0}";

    /// <summary>The key of <see cref="PageDone"/>.</summary>
    public const string PageDoneKey = "team.userNotice.unsubscribe.done";

    /// <summary>The heading once the notice is off; <c>{0}</c> is the notice's name.</summary>
    public const string PageDone = "You will no longer get mail about {0}.";

    /// <summary>The key of <see cref="PageTurnBackOn"/>.</summary>
    public const string PageTurnBackOnKey = "team.userNotice.unsubscribe.turnBackOn";

    /// <summary>How to undo it.</summary>
    public const string PageTurnBackOn = "You can turn it back on at any time in your notice settings.";
}
