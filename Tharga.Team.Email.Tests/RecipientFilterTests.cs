using Tharga.Team.Email;

namespace Tharga.Team.Email.Tests;

/// <summary>
/// Which mail an instance answers for, when one mailbox serves more than one site.
/// </summary>
/// <remarks>
/// <b>The plus-addressing cases are the ones that matter most.</b> A case is corresponded with at
/// <c>support+{caseId}@…</c>, so a filter that compared local parts literally would reject every reply to the
/// toolkit's own mail — and the symptom would be "inbound does not work", not "the filter is wrong".
/// </remarks>
public class RecipientFilterTests
{
    [Fact]
    public void AnUnconfiguredFilter_AcceptsEverything()
    {
        var filter = new RecipientFilter(null);

        Assert.True(filter.AcceptsEverything);
        Assert.True(filter.Accepts("anyone@anywhere.example"));
        Assert.True(filter.AcceptsAny(["anyone@anywhere.example"]));
    }

    [Fact]
    public void AFilterOfOnlyBlankEntries_AcceptsEverything()
    {
        var filter = new RecipientFilter(["", "   ", null]);

        Assert.True(filter.AcceptsEverything);
        Assert.True(filter.Accepts("anyone@anywhere.example"));
    }

    [Fact]
    public void ADomainEntry_AcceptsAnyLocalPartOnThatDomain()
    {
        var filter = new RecipientFilter(["contoso.se"]);

        Assert.True(filter.Accepts("support@contoso.se"));
        Assert.True(filter.Accepts("billing@contoso.se"));
    }

    [Fact]
    public void ADomainEntry_RejectsTheOtherSite()
    {
        var filter = new RecipientFilter(["contoso.se"]);

        Assert.False(filter.Accepts("support@fabrikam.se"));
    }

    [Fact]
    public void AnAddressEntry_AcceptsOnlyThatAddress()
    {
        var filter = new RecipientFilter(["support@contoso.se"]);

        Assert.True(filter.Accepts("support@contoso.se"));
        Assert.False(filter.Accepts("billing@contoso.se"));
    }

    [Fact]
    public void APlusAddressedReplyTo_IsAcceptedByADomainEntry()
    {
        var filter = new RecipientFilter(["contoso.se"]);

        Assert.True(filter.Accepts("support+64f1c2@contoso.se"));
    }

    [Fact]
    public void APlusAddressedReplyTo_IsAcceptedByTheAddressItWasDerivedFrom()
    {
        var filter = new RecipientFilter(["support@contoso.se"]);

        Assert.True(filter.Accepts("support+64f1c2@contoso.se"));
    }

    [Fact]
    public void MatchingIgnoresCase_OnBothSides()
    {
        Assert.True(new RecipientFilter(["Contoso.SE"]).Accepts("Support@contoso.se"));
        Assert.True(new RecipientFilter(["support@contoso.se"]).Accepts("SUPPORT@CONTOSO.SE"));
    }

    [Fact]
    public void ADomainEntryWrittenWithALeadingAt_IsAccepted()
    {
        Assert.True(new RecipientFilter(["@contoso.se"]).Accepts("support@contoso.se"));
    }

    [Fact]
    public void AHeaderCarryingADisplayName_IsMatchedOnItsAddress()
    {
        var filter = new RecipientFilter(["contoso.se"]);

        Assert.True(filter.Accepts("\"Contoso Support\" <support@contoso.se>"));
    }

    [Fact]
    public void SeveralEntries_AreAllHonoured()
    {
        var filter = new RecipientFilter(["contoso.se", "help@fabrikam.se"]);

        Assert.True(filter.Accepts("anything@contoso.se"));
        Assert.True(filter.Accepts("help@fabrikam.se"));
        Assert.False(filter.Accepts("other@fabrikam.se"));
    }

    [Fact]
    public void AcceptsAny_TakesTheMailWhenOneOfItsRecipientsMatches()
    {
        var filter = new RecipientFilter(["contoso.se"]);

        Assert.True(filter.AcceptsAny(["someone@fabrikam.se", "support@contoso.se"]));
        Assert.False(filter.AcceptsAny(["someone@fabrikam.se", "other@example.com"]));
        Assert.False(filter.AcceptsAny([]));
        Assert.False(filter.AcceptsAny(null));
    }

    [Fact]
    public void SomethingThatIsNotAnAddress_IsRejected()
    {
        var filter = new RecipientFilter(["contoso.se"]);

        Assert.False(filter.Accepts("contoso.se"));
        Assert.False(filter.Accepts("@contoso.se"));
        Assert.False(filter.Accepts("support@"));
        Assert.False(filter.Accepts(""));
        Assert.False(filter.Accepts(null));
    }
}
