using Microsoft.EntityFrameworkCore;
using ContosoDashboard.Data;
using ContosoDashboard.Models;

namespace ContosoDashboard.Services;

public interface IDocumentWorkHandler
{
    DocumentWorkKind Kind { get; }
    Task HandleAsync(DocumentDelivery work, CancellationToken cancellationToken);
}

public interface IDocumentWorkProcessor
{
    Task ProcessPendingAsync(CancellationToken cancellationToken);
}

public sealed class DocumentWorkProcessor : IDocumentWorkProcessor
{
    private readonly ApplicationDbContext _context;
    private readonly IReadOnlyDictionary<DocumentWorkKind, IDocumentWorkHandler> _handlers;
    private readonly ILogger<DocumentWorkProcessor> _logger;

    public DocumentWorkProcessor(
        ApplicationDbContext context,
        IEnumerable<IDocumentWorkHandler> handlers,
        ILogger<DocumentWorkProcessor> logger)
    {
        _context = context;
        _handlers = handlers.ToDictionary(handler => handler.Kind);
        _logger = logger;
    }

    public async Task ProcessPendingAsync(CancellationToken cancellationToken)
    {
        var pendingWork = await _context.DocumentDeliveries
            .Where(work => work.Status == DocumentWorkStatus.Pending
                && work.NextAttemptAt <= DateTime.UtcNow)
            .OrderBy(work => work.NextAttemptAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        foreach (var work in pendingWork)
        {
            if (!_handlers.TryGetValue(work.Kind, out var handler))
            {
                _logger.LogWarning(
                    "No document work handler is registered for work kind {WorkKind} and work item {WorkItemId}.",
                    work.Kind,
                    work.DocumentDeliveryId);
                continue;
            }

            await handler.HandleAsync(work, cancellationToken);
        }
    }
}
