using System.Threading.Channels;
using Tharga.Team.Service;

namespace Tharga.Team.Sample.Framework;

/// <summary>
/// Demonstrates background work that runs as a member (Tharga/Team#655): the button on <c>/team-audit</c> hands over who asked and for which team, and this does the work
/// later, after their request is gone, through a service that checks its caller.
/// </summary>
/// <remarks>
/// The report needs <c>reports:export</c>, which a member has from User and up. Try it as a Viewer, and the work is refused and recorded as refused, for the same reason a click
/// on the report itself would be. Both show in the team's audit log with the member's name and Background as the source.
/// </remarks>
public class SampleMemberJob(SampleJobQueue queue, IServiceScopeFactory scopeFactory, ILogger<SampleMemberJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var members = scope.ServiceProvider.GetRequiredService<IBackgroundMemberScope>();
                var reports = scope.ServiceProvider.GetRequiredService<ISampleReportService>();

                await members.RunAsAsync(job.TeamKey, job.UserKey, () => reports.ExportAsync(job.TeamKey));
            }
            catch (UnauthorizedAccessException e)
            {
                logger.LogWarning("The sample report was not made: {Reason}", e.Message);
            }
        }
    }
}

/// <summary>Who asked for the sample report, and for which team. Keys only, so nothing about what they may do is carried along: that is read when the work runs.</summary>
public sealed record SampleJob(string TeamKey, string UserKey);

/// <summary>Where a page leaves work for <see cref="SampleMemberJob"/>. In memory, for a sample; a real host keeps it in its database or a message broker.</summary>
public sealed class SampleJobQueue
{
    private readonly Channel<SampleJob> _jobs = Channel.CreateUnbounded<SampleJob>();

    public void Add(SampleJob job) => _jobs.Writer.TryWrite(job);

    public IAsyncEnumerable<SampleJob> ReadAllAsync(CancellationToken cancellationToken) => _jobs.Reader.ReadAllAsync(cancellationToken);
}

/// <summary>A checked service of the host's own, which a page and the background job call alike.</summary>
public interface ISampleReportService
{
    [RequireScope("reports:export")]
    Task ExportAsync(string teamKey);
}

public sealed class SampleReportService(ILogger<SampleReportService> logger) : ISampleReportService
{
    public Task ExportAsync(string teamKey)
    {
        logger.LogInformation("The sample report for team {TeamKey} was made.", teamKey);
        return Task.CompletedTask;
    }
}
