using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Events.Users;
using MediaBrowser.Controller.Events;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Reef.Shared;

/// <summary>
/// When a user is deleted from Jellyfin, what a plugin remembers of them goes too. Looks also a little after every start,
/// for who was deleted while the plugin wasn't there. Compiled into each plugin that keeps something about its users.
/// </summary>
public sealed class DeletedUsers : IEventConsumer<UserDeletedEventArgs>, IHostedService
{
    private static Action<IReadOnlySet<Guid>>? _keepOnly;
    private readonly IUserManager _users;
    private readonly ILogger<DeletedUsers> _logger;
    private readonly CancellationTokenSource _stop = new();

    /// <summary>Initializes a new instance of the <see cref="DeletedUsers"/> class.</summary>
    /// <param name="users">Jellyfin's users.</param>
    /// <param name="logger">Logger.</param>
    public DeletedUsers(IUserManager users, ILogger<DeletedUsers> logger)
    {
        _users = users;
        _logger = logger;
    }

    /// <summary>Registers it for a plugin.</summary>
    /// <param name="services">The plugin's services.</param>
    /// <param name="keepOnly">Forgets everything that isn't of these users.</param>
    public static void Register(IServiceCollection services, Action<IReadOnlySet<Guid>> keepOnly)
    {
        _keepOnly = keepOnly;
        services.AddScoped<IEventConsumer<UserDeletedEventArgs>, DeletedUsers>();
        services.AddHostedService<DeletedUsers>();
    }

    /// <inheritdoc />
    public Task OnEvent(UserDeletedEventArgs eventArgs)
    {
        Tidy(eventArgs.Argument.Id);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = Task.Delay(TimeSpan.FromMinutes(1), _stop.Token).ContinueWith(_ => Tidy(null), _stop.Token, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _stop.Cancel();
        return Task.CompletedTask;
    }

    private void Tidy(Guid? gone)
    {
        try
        {
            var there = _users.GetUsersIds().Where(id => id != gone).ToHashSet();

            // A server always has a user: an empty list means it couldn't be read, not that everyone is gone.
            if (there.Count > 0)
            {
                _keepOnly?.Invoke(there);
            }
        }
        catch (Exception e)
        {
            _logger.LogWarning("What was remembered of deleted users is still there, and goes at the next start: {Message}", e.Message);
        }
    }
}
