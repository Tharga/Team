namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The cancel button is always the rightmost button in its row.
/// </summary>
/// <remarks>
/// A source-scanning test rather than a reflection one, because button order lives in markup and there
/// is nothing in the compiled component to reflect over. It is worth the oddity: the convention is
/// invisible at the point of writing a dialog, four of them had drifted, and the two that were right
/// were right only because they use the shared <c>CancelButton</c> component.
/// <para>
/// Scope is deliberately narrow — a dialog's footer: a horizontal <c>RadzenStack</c> with a cancel button, in a dialog
/// (<see cref="DialogMarkup.IsDialogFooter"/>). That is the shape every dialog footer in this codebase uses, and widening it
/// reports toolbars where the rule does not apply: the users list's toolbar has a cancel that stops a read in progress, in an
/// <c>if</c> branch whose <c>else</c> holds the button after it. Rows are paired by depth and a cancel labelled through a text key
/// counts (<see cref="DialogMarkup"/>), so a footer nested in an outer stack, or one with a hand-rolled cancel, is checked too.
/// </para>
/// </remarks>
public class DialogButtonOrderTests
{
    public static TheoryData<string> RazorFiles()
    {
        var data = new TheoryData<string>();
        foreach (var file in DialogMarkup.SourceFiles("*.razor")) data.Add(file);
        return data;
    }

    [Theory]
    [MemberData(nameof(RazorFiles))]
    public void CancelIsTheRightmostButtonInItsRow(string relativePath)
    {
        foreach (var row in DialogMarkup.Rows(relativePath, DialogMarkup.Read(relativePath)).Where(DialogMarkup.IsDialogFooter))
        {
            var cancelIndex = row.CancelIndex;

            Assert.True(cancelIndex == row.Buttons.Count - 1,
                $"{row}: the cancel button is at position {cancelIndex + 1} of {row.Buttons.Count} " +
                $"in its row; it must be last so it sits on the far right.\n\n{row.Markup.Trim()}");
        }
    }

    /// <summary>
    /// The guard finds files at all. A source scan that silently matches nothing passes forever, which
    /// would be worse than not having it — it would read as "every dialog checked".
    /// </summary>
    [Fact]
    public void TheGuard_FindsRazorFilesToCheck()
    {
        Assert.NotEmpty(RazorFiles());
    }

    /// <summary>And the dialog footers, including the ones the scan used to miss; a page's toolbar is not one.</summary>
    [Fact]
    public void TheGuard_FindsTheDialogFooters()
    {
        var rows = DialogMarkup.SourceFiles("*.razor")
            .SelectMany(f => DialogMarkup.Rows(f, DialogMarkup.Read(f)))
            .Where(DialogMarkup.IsDialogFooter)
            .Select(r => Path.GetFileName(r.File))
            .ToArray();

        Assert.Contains("TeamDialog.razor", rows);
        Assert.Contains("UserEmailDialog.razor", rows);       // a hand-rolled cancel, labelled through a text key
        Assert.Contains("TeamActionsMenu.razor", rows);       // a dialog built inline
        Assert.DoesNotContain("UsersListView.razor", rows);
        Assert.True(rows.Length >= 15, $"Only {rows.Length} dialog footers were found, so the scan is missing some.");
    }

    /// <summary>And that it actually rejects the shape it exists to catch.</summary>
    [Fact]
    public void TheGuard_DetectsACancelButtonThatIsNotLast()
    {
        const string bad = """
            <RadzenStack Orientation="Orientation.Horizontal" JustifyContent="JustifyContent.End">
                <RadzenButton Text="Cancel" Click="@(_ => ds.Close(false))" />
                <RadzenButton Text="Save" Click="@(_ => ds.Close(true))" />
            </RadzenStack>
            """;

        var row = Assert.Single(DialogMarkup.Rows("Bad.razor", bad));

        Assert.Equal(2, row.Buttons.Count);
        Assert.Equal(0, row.CancelIndex);          // found it...
        Assert.NotEqual(row.Buttons.Count - 1, row.CancelIndex);   // ...and it is not last, so the theory would fail
    }

    /// <summary>The shared <c>CancelButton</c> component counts as a cancel button, not just a Radzen one.</summary>
    [Fact]
    public void TheGuard_RecognisesTheSharedCancelButtonComponent()
    {
        const string good = """
            <RadzenStack Orientation="Orientation.Horizontal" JustifyContent="JustifyContent.Right">
                <RadzenButton ButtonType="ButtonType.Submit" Text="OK" Icon="check_circle" />
                <CancelButton Click="CloseDialog" />
            </RadzenStack>
            """;

        var row = Assert.Single(DialogMarkup.Rows("Good.razor", good));

        Assert.Equal(2, row.Buttons.Count);
        Assert.Equal(row.Buttons.Count - 1, row.CancelIndex);
    }

    /// <summary>A cancel labelled through a text key counts too; four hand-rolled ones were invisible to the guard before.</summary>
    [Fact]
    public void TheGuard_RecognisesACancelLabelledThroughATextKey()
    {
        const string bad = """
            <RadzenStack Orientation="Orientation.Horizontal" JustifyContent="JustifyContent.End">
                <RadzenButton Text="@_text[UserEmailDialogText.Cancel]" Click="@(() => DialogService.Close(false))" />
                <RadzenButton Text="@_text[UserEmailDialogText.Ok]" ButtonType="ButtonType.Submit" />
            </RadzenStack>
            """;

        var row = Assert.Single(DialogMarkup.Rows("Bad.razor", bad));

        Assert.Equal(0, row.CancelIndex);
    }

    /// <summary>
    /// A row nested in an outer stack is found, and only its own buttons count. A non-greedy match would end at the inner
    /// <c>&lt;/RadzenStack&gt;</c> and read the outer stack's first part as the row.
    /// </summary>
    [Fact]
    public void TheGuard_FindsARowNestedInAnOuterStack()
    {
        const string bad = """
            <RadzenStack Orientation="Orientation.Horizontal" Gap="1rem">
                <RadzenButton Text="Help" />
                <RadzenStack Orientation="Orientation.Vertical">
                    <RadzenLabel Text="Name" />
                </RadzenStack>
                <RadzenStack Orientation="Orientation.Horizontal" JustifyContent="JustifyContent.End">
                    <CancelButton Click="CloseDialog" />
                    <RadzenButton Text="OK" ButtonType="ButtonType.Submit" />
                </RadzenStack>
            </RadzenStack>
            """;

        var rows = DialogMarkup.Rows("Bad.razor", bad).ToArray();

        var footer = Assert.Single(rows, r => r.CancelIndex >= 0);
        Assert.Equal(2, footer.Buttons.Count);
        Assert.Equal(0, footer.CancelIndex);
    }
}
