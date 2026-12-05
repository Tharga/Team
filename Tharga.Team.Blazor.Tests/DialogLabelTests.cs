namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// What a dialog's confirming button says (Tharga/Team#606): <c>OK</c> on an ordinary confirmation, and the action's own verb where the action
/// cannot be taken back or is a named action of its own, because a generic label on something irreversible understates it. Labels are text keys, so
/// a host can override any of them; this pins the defaults.
/// </summary>
/// <remarks>
/// Source-scanning, like <see cref="DialogButtonOrderTests"/>: the confirming button is the one just left of the cancel in a dialog's footer
/// (<see cref="DialogMarkup.IsDialogFooter"/>), and a label is checked through the <see cref="Framework.TextKey"/> it names. Every
/// <c>DialogService.Confirm</c> passes its own title and button labels, since Radzen's fallbacks ("Confirm", "Ok", "Cancel") are English whatever the
/// host's language and cannot be overridden.
/// </remarks>
public class DialogLabelTests
{
    /// <summary>
    /// The confirming labels that name their action instead of saying <c>OK</c>: destructive actions, and actions that are more than confirming a form.
    /// Adding to this list is a decision about a label, not a way to quiet the test.
    /// </summary>
    private static readonly string[] NamedActions =
    [
        // Destructive: cannot be taken back from where it is done.
        "DeleteUserDialogText.Delete",
        "TeamComponentText.Transfer",
        "TeamComponentText.ConfirmDeleteTeamAccept",
        "TeamComponentText.ConfirmRemoveMemberAccept",
        "TeamComponentText.ConfirmLeaveTeamAccept",
        "TeamsListViewText.DeleteOk",
        "ApiKeyViewText.ConfirmDeleteAccept",
        "ApiKeyViewText.ConfirmRegenerateAccept",
        "TeamMailAddressViewText.ConfirmRotateAccept",

        // Named actions.
        "AccessSimulationDialogText.Start",
        "TeamAccessRequestText.Send",
        "TeamAccessRequestText.Approve",
        "LinkIdentityDialogText.Link",
        "SupportCasesViewText.Close",
        "SupportAcrossTeamsViewText.CloseAnyway",
        "SupportQueueViewText.ConfirmCloseAccept",
        "PostmasterViewText.ConfirmArchiveAccept",
        "ContactMessageComposeViewText.ConfirmSend",
        "UserMessageComposeViewText.ConfirmSend"
    ];

    private const string Ok = "OK";

    public static TheoryData<string> RazorFiles()
    {
        var data = new TheoryData<string>();
        foreach (var file in DialogMarkup.SourceFiles("*.razor")) data.Add(file);
        return data;
    }

    public static TheoryData<string> SourceFiles()
    {
        var data = new TheoryData<string>();
        foreach (var file in DialogMarkup.SourceFiles("*.razor", "*.cs")) data.Add(file);
        return data;
    }

    [Theory]
    [MemberData(nameof(RazorFiles))]
    public void ADialogsConfirmingButton_SaysOK_UnlessItNamesItsAction(string relativePath)
    {
        foreach (var row in DialogMarkup.Rows(relativePath, DialogMarkup.Read(relativePath)).Where(DialogMarkup.IsDialogFooter))
        {
            var confirming = row.ConfirmingButton;
            if (confirming == null) continue;

            var problem = LabelProblem(DialogMarkup.LabelOf(confirming));
            Assert.True(problem == null, $"{row}: the confirming button {problem}\n\n{row.Markup.Trim()}");
        }
    }

    [Theory]
    [MemberData(nameof(SourceFiles))]
    public void AConfirm_PassesItsOwnTitleAndLabels(string relativePath)
    {
        foreach (var call in DialogMarkup.ConfirmCalls(relativePath, DialogMarkup.Read(relativePath)))
        {
            var problem = ConfirmProblem(call.Arguments);
            Assert.True(problem == null, $"{call}: DialogService.Confirm {problem}\n\n{call.Arguments.Trim()}");
        }
    }

    /// <summary>Every named action is a text key that exists, so a renamed key cannot leave a stale entry behind that permits nothing.</summary>
    [Fact]
    public void EveryNamedAction_IsATextKey()
    {
        Assert.All(NamedActions, reference => Assert.True(DialogMarkup.Resolve(reference) != null, $"'{reference}' is not a text key."));
    }

    /// <summary>The scans find what they exist to check; one that matches nothing passes forever.</summary>
    [Fact]
    public void TheGuard_FindsDialogFootersAndConfirms()
    {
        var footers = DialogMarkup.SourceFiles("*.razor")
            .SelectMany(f => DialogMarkup.Rows(f, DialogMarkup.Read(f)))
            .Where(DialogMarkup.IsDialogFooter)
            .ToArray();
        var confirms = DialogMarkup.SourceFiles("*.razor", "*.cs")
            .SelectMany(f => DialogMarkup.ConfirmCalls(f, DialogMarkup.Read(f)))
            .ToArray();

        Assert.True(footers.Length >= 15, $"Only {footers.Length} dialog footers were found.");
        // A floor that shows the scan still finds them, not a count to keep: a confirmation that becomes a dialog of its own (changing a team's mail
        // address, Tharga/Team#563) moves to the footers.
        Assert.True(confirms.Length >= 15, $"Only {confirms.Length} DialogService.Confirm calls were found.");
        Assert.DoesNotContain(footers, f => f.File.EndsWith("UsersListView.razor", StringComparison.Ordinal)); // a page's toolbar is no dialog
    }

    [Fact]
    public void TheGuard_RejectsADialogThatSaysSave()
    {
        const string bad = """
            <RadzenStack Orientation="Orientation.Horizontal" JustifyContent="JustifyContent.End">
                <RadzenButton Text="@_text[ApiKeyViewText.Save]" Click="Save" />
                <CancelButton Click="Cancel" />
            </RadzenStack>
            """;

        var row = Assert.Single(DialogMarkup.Rows("SomeDialog.razor", bad));

        Assert.True(DialogMarkup.IsDialogFooter(row));
        Assert.NotNull(LabelProblem(DialogMarkup.LabelOf(row.ConfirmingButton)));
    }

    [Fact]
    public void TheGuard_AcceptsOKAndANamedAction()
    {
        Assert.Null(LabelProblem("@_text[TeamDialogText.Ok]"));
        Assert.Null(LabelProblem("OK"));
        Assert.Null(LabelProblem("@(AsStaff ? _staff[SupportAcrossTeamsViewText.CloseAnyway] : _member[SupportCasesViewText.Close])"));
    }

    [Fact]
    public void TheGuard_RejectsAConfirmWithRadzensLabels()
    {
        Assert.NotNull(ConfirmProblem("Text.Format(TeamComponentText.ConfirmDeleteTeam, Team.Name)"));
        Assert.NotNull(ConfirmProblem("_text[X.Body], _text[ApiKeyViewText.ConfirmLockTitle]"));
        Assert.NotNull(ConfirmProblem("warning, _text[TeamAccessRequestText.ApproveTitle], new ConfirmOptions { OkButtonText = _text[TeamAccessRequestText.Approve] }"));
        Assert.Null(ConfirmProblem(
            "_text[X.Body], _text[TeamsListViewText.DeleteTitle], new ConfirmOptions { OkButtonText = _text[TeamsListViewText.DeleteOk], CancelButtonText = _text[TeamsListViewText.DeleteCancel] }"));
    }

    /// <summary>Why a confirming label breaks the rule, or null when it keeps it.</summary>
    private static string LabelProblem(string label)
    {
        if (label == null) return "has no Text.";

        var keys = DialogMarkup.KeysIn(label);
        if (keys.Length == 0) return label == Ok ? null : $"says '{label}'; an ordinary confirmation says '{Ok}'.";

        foreach (var reference in keys)
        {
            if (NamedActions.Contains(reference, StringComparer.Ordinal)) continue;

            var key = DialogMarkup.Resolve(reference);
            if (key == null) return $"names '{reference}', which is not a text key this test can read.";
            if (key.Value.Default != Ok) return $"says '{key.Value.Default}' ({reference}); an ordinary confirmation says '{Ok}'. A destructive or named action belongs in {nameof(NamedActions)}.";
        }

        return null;
    }

    /// <summary>Why a <c>DialogService.Confirm</c> call breaks the rule, or null when it keeps it.</summary>
    private static string ConfirmProblem(string arguments)
    {
        // Confirm(message, title, options): positional, or with options (and title) named.
        var count = DialogMarkup.ArgumentCount(arguments);
        var namedOptions = arguments.Contains("options:", StringComparison.Ordinal);
        var namedTitle = arguments.Contains("title:", StringComparison.Ordinal);

        if (count < 3 && !namedOptions) return "passes no ConfirmOptions, so Radzen labels the buttons in English.";
        if (count < 2 || (namedOptions && !namedTitle && count < 3)) return "passes no title, so Radzen titles it 'Confirm' in English.";
        if (!arguments.Contains("OkButtonText", StringComparison.Ordinal)) return "passes no OkButtonText, so Radzen's 'Ok' is shown.";
        if (!arguments.Contains("CancelButtonText", StringComparison.Ordinal)) return "passes no CancelButtonText, so Radzen's 'Cancel' is shown.";

        var ok = System.Text.RegularExpressions.Regex.Match(arguments, @"OkButtonText\s*=\s*([^,}]+)");
        var problem = LabelProblem(ok.Groups[1].Value.Trim());
        return problem == null ? null : $"OkButtonText {problem}";
    }
}
