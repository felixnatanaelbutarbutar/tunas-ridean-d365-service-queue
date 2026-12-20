using Microsoft.AspNetCore.SignalR;

namespace TunasRidean.ServiceQueue.Host.Hubs;

public class QueueHub : Hub
{
    public async Task JoinBranch(string branchCode)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, branchCode.ToUpperInvariant());
    }
}
