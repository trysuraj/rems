using Rems.Modules.Investment.Domain;
using Rems.SharedKernel.Exceptions;

namespace Rems.UnitTests;

public class InvestorTests
{
    [Fact]
    public void Create_normalises_the_number_and_defaults_to_active()
    {
        var investor = Investor.Create(" ivr-0001 ", " Mkoba Family Office ", InvestorType.Individual,
            " office@mkoba.co.tz ", "+255 754 100 100", " Tanzania ", " Founding investor ");

        Assert.Equal("IVR-0001", investor.Number);
        Assert.Equal("Mkoba Family Office", investor.Name);
        Assert.Equal(InvestorType.Individual, investor.Type);
        Assert.Equal(InvestorStatus.Active, investor.Status);
        Assert.Equal("office@mkoba.co.tz", investor.Email);
        Assert.Equal("Tanzania", investor.Country);
        Assert.Equal("Founding investor", investor.Notes);
    }

    [Fact]
    public void Create_requires_a_number_and_a_name()
    {
        Assert.Equal("investor.number.required", Assert.Throws<DomainException>(() =>
            Investor.Create(" ", "Mkoba", InvestorType.Individual, null, null, null, null)).Code);

        Assert.Equal("investor.name.required", Assert.Throws<DomainException>(() =>
            Investor.Create("IVR-0001", " ", InvestorType.Individual, null, null, null, null)).Code);
    }

    [Fact]
    public void Update_changes_type_and_status_and_clears_blank_fields()
    {
        var investor = Investor.Create("IVR-0002", "Coastline", InvestorType.Corporate,
            "deals@coastline.co.tz", "+255 1", "Tanzania", "Notes");

        investor.Update(" Coastline Capital ", InvestorType.Institutional, InvestorStatus.Inactive,
            " ", "  ", null, " ");

        Assert.Equal("Coastline Capital", investor.Name);
        Assert.Equal(InvestorType.Institutional, investor.Type);
        Assert.Equal(InvestorStatus.Inactive, investor.Status);
        Assert.Null(investor.Email);
        Assert.Null(investor.Phone);
        Assert.Null(investor.Country);
        Assert.Null(investor.Notes);
    }
}

public class InvestmentVehicleTests
{
    private static readonly DateOnly Today = new(2026, 1, 15);

    [Fact]
    public void Create_normalises_and_starts_as_draft()
    {
        var investment = InvestmentVehicle.Create(" ivs-2026-0001 ", " Palm Grove Income Fund ",
            " Residential ", 5_000_000m, " usd ", Today, " Rental income ");

        Assert.Equal("IVS-2026-0001", investment.Number);
        Assert.Equal("Palm Grove Income Fund", investment.Name);
        Assert.Equal("Residential", investment.AssetClass);
        Assert.Equal(5_000_000m, investment.TargetAmount);
        Assert.Equal("USD", investment.Currency);
        Assert.Equal(InvestmentStatus.Draft, investment.Status);
        Assert.Equal(Today, investment.OpenDate);
        Assert.Equal("Rental income", investment.Notes);
    }

    [Fact]
    public void Target_must_be_positive_and_a_name_is_required()
    {
        Assert.Equal("investment.target.invalid", Assert.Throws<DomainException>(() =>
            InvestmentVehicle.Create("IVS-1", "Fund", "Residential", 0m, "USD", Today, null)).Code);

        Assert.Equal("investment.name.required", Assert.Throws<DomainException>(() =>
            InvestmentVehicle.Create("IVS-1", " ", "Residential", 1m, "USD", Today, null)).Code);
    }

    [Fact]
    public void Update_opens_the_vehicle_and_validates_dates()
    {
        var investment = InvestmentVehicle.Create("IVS-1", "Fund", "Residential",
            1_000m, "USD", Today, null);

        investment.Update("Fund II", "Industrial", 2_000m, "EUR",
            Today, Today.AddMonths(6), InvestmentStatus.Open, "Updated");

        Assert.Equal("Fund II", investment.Name);
        Assert.Equal("Industrial", investment.AssetClass);
        Assert.Equal(2_000m, investment.TargetAmount);
        Assert.Equal("EUR", investment.Currency);
        Assert.Equal(InvestmentStatus.Open, investment.Status);
        Assert.Equal(Today.AddMonths(6), investment.CloseDate);

        Assert.Equal("investment.dates.invalid", Assert.Throws<DomainException>(() =>
            investment.Update("Fund II", "Industrial", 2_000m, "EUR",
                Today, Today.AddDays(-1), InvestmentStatus.Open, null)).Code);
    }
}

public class CommitmentTests
{
    private static readonly DateOnly Today = new(2026, 2, 1);

    [Fact]
    public void Create_defaults_to_active_and_rounds_the_amount()
    {
        var commitment = Commitment.Create(" cmt-2026-0001 ", Guid.NewGuid(), Guid.NewGuid(),
            1_250_000.005m, Today, " Anchor commitment ");

        Assert.Equal("CMT-2026-0001", commitment.Number);
        Assert.Equal(1_250_000.01m, commitment.Amount);
        Assert.Equal(CommitmentStatus.Active, commitment.Status);
        Assert.Equal("Anchor commitment", commitment.Notes);
    }

    [Fact]
    public void Create_requires_an_investor_and_an_investment()
    {
        Assert.Equal("commitment.investor.required", Assert.Throws<DomainException>(() =>
            Commitment.Create("CMT-1", Guid.Empty, Guid.NewGuid(), 1m, Today, null)).Code);

        Assert.Equal("commitment.investment.required", Assert.Throws<DomainException>(() =>
            Commitment.Create("CMT-1", Guid.NewGuid(), Guid.Empty, 1m, Today, null)).Code);
    }

    [Fact]
    public void Amount_must_be_positive()
    {
        Assert.Equal("commitment.amount.invalid", Assert.Throws<DomainException>(() =>
            Commitment.Create("CMT-1", Guid.NewGuid(), Guid.NewGuid(), 0m, Today, null)).Code);
    }

    [Fact]
    public void Lifecycle_only_allows_one_terminal_transition()
    {
        var withdrawn = Commitment.Create("CMT-1", Guid.NewGuid(), Guid.NewGuid(), 100m, Today, null);
        withdrawn.Withdraw();
        Assert.Equal(CommitmentStatus.Withdrawn, withdrawn.Status);
        Assert.Equal("commitment.not_active",
            Assert.Throws<DomainException>(withdrawn.Withdraw).Code);

        var completed = Commitment.Create("CMT-2", Guid.NewGuid(), Guid.NewGuid(), 100m, Today, null);
        completed.Complete();
        Assert.Equal(CommitmentStatus.Completed, completed.Status);
        Assert.Equal("commitment.not_active",
            Assert.Throws<DomainException>(completed.Complete).Code);
    }
}

public class CapitalCallTests
{
    private static readonly DateOnly Today = new(2026, 3, 1);
    private static readonly DateTimeOffset Now = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private static CapitalCall NewCall()
    {
        var call = CapitalCall.Create(" cal-2026-0001 ", Guid.NewGuid(), Today, Today.AddDays(30),
            1_000m, " Construction draw ", " First call ");
        call.ReplaceLines([
            CapitalCallLine.Create(Guid.NewGuid(), 600m),
            CapitalCallLine.Create(Guid.NewGuid(), 400m)
        ]);
        return call;
    }

    [Fact]
    public void Create_starts_as_draft_and_lines_must_add_up()
    {
        var call = NewCall();

        Assert.Equal("CAL-2026-0001", call.Number);
        Assert.Equal(CallStatus.Draft, call.Status);
        Assert.Equal(2, call.Lines.Count);
        Assert.Equal(1_000m, call.Amount);
    }

    [Fact]
    public void Lines_must_match_the_call_amount()
    {
        var call = CapitalCall.Create("CAL-1", Guid.NewGuid(), Today, Today.AddDays(10),
            1_000m, null, null);

        Assert.Equal("call.lines.total", Assert.Throws<DomainException>(() =>
            call.ReplaceLines([
                CapitalCallLine.Create(Guid.NewGuid(), 600m),
                CapitalCallLine.Create(Guid.NewGuid(), 300m)
            ])).Code);
    }

    [Fact]
    public void Due_date_cannot_precede_the_call_date()
    {
        Assert.Equal("call.due_date.invalid", Assert.Throws<DomainException>(() =>
            CapitalCall.Create("CAL-1", Guid.NewGuid(), Today, Today.AddDays(-1),
                1m, null, null)).Code);
    }

    [Fact]
    public void Issue_then_settle_is_the_only_forward_path()
    {
        var call = NewCall();

        Assert.Equal("call.not_issued",
            Assert.Throws<DomainException>(() => call.Settle(Now)).Code);

        call.Issue(Now);
        Assert.Equal(CallStatus.Issued, call.Status);
        Assert.Equal(Now, call.IssuedAt);
        Assert.Equal("call.not_draft",
            Assert.Throws<DomainException>(() => call.Issue(Now)).Code);

        call.Settle(Now);
        Assert.Equal(CallStatus.Settled, call.Status);
        Assert.Equal(Now, call.SettledAt);
    }

    [Fact]
    public void Cancel_only_applies_before_settlement()
    {
        var draft = NewCall();
        draft.Cancel();
        Assert.Equal(CallStatus.Cancelled, draft.Status);

        var settled = NewCall();
        settled.Issue(Now);
        settled.Settle(Now);
        Assert.Equal("call.not_cancellable",
            Assert.Throws<DomainException>(settled.Cancel).Code);
    }
}

public class DistributionTests
{
    private static readonly DateOnly Today = new(2026, 4, 1);
    private static readonly DateTimeOffset Now = new(2026, 4, 1, 9, 0, 0, TimeSpan.Zero);

    private static Distribution NewDistribution()
    {
        var distribution = Distribution.Create(" dst-2026-0001 ", Guid.NewGuid(), Today,
            500m, DistributionType.Income, " Quarterly income ");
        distribution.ReplaceLines([
            DistributionLine.Create(Guid.NewGuid(), 300m),
            DistributionLine.Create(Guid.NewGuid(), 200m)
        ]);
        return distribution;
    }

    [Fact]
    public void Create_starts_as_draft_and_lines_must_add_up()
    {
        var distribution = NewDistribution();

        Assert.Equal("DST-2026-0001", distribution.Number);
        Assert.Equal(DistributionStatus.Draft, distribution.Status);
        Assert.Equal(DistributionType.Income, distribution.Type);
        Assert.Equal(2, distribution.Lines.Count);
    }

    [Fact]
    public void Amount_must_be_positive()
    {
        Assert.Equal("distribution.amount.invalid", Assert.Throws<DomainException>(() =>
            Distribution.Create("DST-1", Guid.NewGuid(), Today, 0m,
                DistributionType.Capital, null)).Code);
    }

    [Fact]
    public void Approve_then_pay_is_the_only_forward_path()
    {
        var distribution = NewDistribution();

        Assert.Equal("distribution.not_approved",
            Assert.Throws<DomainException>(() => distribution.Pay(Now)).Code);

        distribution.Approve(Now);
        Assert.Equal(DistributionStatus.Approved, distribution.Status);
        Assert.Equal(Now, distribution.ApprovedAt);

        distribution.Pay(Now);
        Assert.Equal(DistributionStatus.Paid, distribution.Status);
        Assert.Equal(Now, distribution.PaidAt);
        Assert.Equal("distribution.not_draft",
            Assert.Throws<DomainException>(() => distribution.Approve(Now)).Code);
    }

    [Fact]
    public void Cancel_only_applies_before_payment()
    {
        var draft = NewDistribution();
        draft.Cancel();
        Assert.Equal(DistributionStatus.Cancelled, draft.Status);

        var paid = NewDistribution();
        paid.Approve(Now);
        paid.Pay(Now);
        Assert.Equal("distribution.not_cancellable",
            Assert.Throws<DomainException>(paid.Cancel).Code);
    }
}
