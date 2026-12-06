namespace Tharga.Team.Blazor.Framework;

/// <summary>The keys of the text automatic notices carry outside one component — the deliveries both notice views name, and the mail around the notices — listed here so a host can translate them from <see cref="ThargaTextKeys.All"/>.</summary>
public static class UserNoticeText
{
    /// <summary>The delivery that mails a notice as it happens.</summary>
    public static readonly TextKey AtOnce = new("team.userNotice.delivery.atOnce", "At once");

    /// <summary>The delivery that lists a notice in one mail a day.</summary>
    public static readonly TextKey Digest = new("team.userNotice.delivery.digest", "Daily summary");

    /// <summary>The accessible name of the choice between the deliveries.</summary>
    public static readonly TextKey Delivery = new("team.userNotice.delivery.label", "Delivery");

    /// <summary>The link under a single notice that opens the thing it is about.</summary>
    public static readonly TextKey MailOpen = new(UserNoticeTexts.OpenKey, UserNoticeTexts.Open);

    /// <summary>The subject of one mail carrying several of the same notice; <c>{0}</c> is the notice's name and <c>{1}</c> how many.</summary>
    public static readonly TextKey MailSeveralSubject = new(UserNoticeTexts.SeveralSubjectKey, UserNoticeTexts.SeveralSubject);

    /// <summary>The subject of the daily summary; <c>{0}</c> is how many notices it lists.</summary>
    public static readonly TextKey MailDigestSubject = new(UserNoticeTexts.DigestSubjectKey, UserNoticeTexts.DigestSubject);

    /// <summary>The sentence opening the daily summary.</summary>
    public static readonly TextKey MailDigestIntro = new(UserNoticeTexts.DigestIntroKey, UserNoticeTexts.DigestIntro);

    /// <summary>Why a mail about one notice came; <c>{0}</c> is the notice's name.</summary>
    public static readonly TextKey MailFooterReason = new(UserNoticeTexts.FooterReasonKey, UserNoticeTexts.FooterReason);

    /// <summary>Why the daily summary came.</summary>
    public static readonly TextKey MailDigestReason = new(UserNoticeTexts.DigestReasonKey, UserNoticeTexts.DigestReason);

    /// <summary>The link that turns a notice off, in a mail's footer and under each notice in the daily summary.</summary>
    public static readonly TextKey MailTurnOff = new(UserNoticeTexts.TurnOffKey, UserNoticeTexts.TurnOff);

    /// <summary>The link to where a user chooses their notices.</summary>
    public static readonly TextKey Settings = new(UserNoticeTexts.SettingsKey, UserNoticeTexts.Settings);

    /// <summary>The heading of the page a turn-off link opens; <c>{0}</c> is the notice's name.</summary>
    public static readonly TextKey UnsubscribeQuestion = new(UserNoticeTexts.PageQuestionKey, UserNoticeTexts.PageQuestion);

    /// <summary>What turning the notice off leaves alone; <c>{0}</c> is the product or sender's name.</summary>
    public static readonly TextKey UnsubscribeOnlyThis = new(UserNoticeTexts.PageOnlyThisKey, UserNoticeTexts.PageOnlyThis);

    /// <summary>The button that turns the notice off; <c>{0}</c> is the notice's name.</summary>
    public static readonly TextKey UnsubscribeStop = new(UserNoticeTexts.PageStopKey, UserNoticeTexts.PageStop);

    /// <summary>The heading once the notice is off; <c>{0}</c> is the notice's name.</summary>
    public static readonly TextKey UnsubscribeDone = new(UserNoticeTexts.PageDoneKey, UserNoticeTexts.PageDone);

    /// <summary>How to turn the notice back on.</summary>
    public static readonly TextKey UnsubscribeTurnBackOn = new(UserNoticeTexts.PageTurnBackOnKey, UserNoticeTexts.PageTurnBackOn);

    /// <summary>Every key here.</summary>
    public static readonly TextKey[] All =
    [
        AtOnce, Digest, Delivery, MailOpen, MailSeveralSubject, MailDigestSubject, MailDigestIntro, MailFooterReason, MailDigestReason, MailTurnOff, Settings,
        UnsubscribeQuestion, UnsubscribeOnlyThis, UnsubscribeStop, UnsubscribeDone, UnsubscribeTurnBackOn
    ];

    /// <summary>The key naming <paramref name="delivery"/>.</summary>
    public static TextKey For(UserNoticeDelivery delivery) => delivery == UserNoticeDelivery.Digest ? Digest : AtOnce;
}
