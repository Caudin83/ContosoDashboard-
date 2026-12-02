using Microsoft.EntityFrameworkCore;
using ContosoDashboard.Data;
using ContosoDashboard.Models;

namespace ContosoDashboard.Services;

public interface IDocumentAuthorizationService
{
    Task<bool> CanReadAsync(int documentId, int requestingUserId, CancellationToken cancellationToken = default);
    Task<bool> CanManageAsync(int documentId, int requestingUserId, CancellationToken cancellationToken = default);
    Task<bool> CanUploadToProjectAsync(int projectId, int requestingUserId, CancellationToken cancellationToken = default);
}

public sealed class DocumentAuthorizationService : IDocumentAuthorizationService
{
    private readonly ApplicationDbContext _context;

    public DocumentAuthorizationService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> CanReadAsync(
        int documentId,
        int requestingUserId,
        CancellationToken cancellationToken = default)
    {
        var document = await GetActiveDocumentAsync(documentId, cancellationToken);
        if (document is null)
        {
            return false;
        }

        var user = await _context.Users
            .AsNoTracking()
            .Where(candidate => candidate.UserId == requestingUserId)
            .Select(candidate => new { candidate.Role, candidate.Department })
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null)
        {
            return false;
        }

        if (user.Role == UserRole.Administrator || document.UploadedByUserId == requestingUserId)
        {
            return true;
        }

        var ownerDepartment = await _context.Users
            .AsNoTracking()
            .Where(owner => owner.UserId == document.UploadedByUserId)
            .Select(owner => owner.Department)
            .SingleOrDefaultAsync(cancellationToken);

        if (user.Role == UserRole.TeamLead
            && !string.IsNullOrWhiteSpace(user.Department)
            && string.Equals(user.Department, ownerDepartment, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (document.ProjectId.HasValue)
        {
            var projectAccess = await _context.Projects
                .AsNoTracking()
                .Where(project => project.ProjectId == document.ProjectId.Value)
                .Select(project => new
                {
                    IsManager = project.ProjectManagerId == requestingUserId,
                    IsMember = project.ProjectMembers.Any(member => member.UserId == requestingUserId)
                })
                .SingleOrDefaultAsync(cancellationToken);
            if (projectAccess is { IsManager: true } or { IsMember: true })
            {
                return true;
            }
        }

        return await _context.DocumentShares
            .AsNoTracking()
            .AnyAsync(share =>
                    share.DocumentId == documentId
                    && (share.RecipientUserId == requestingUserId
                        || (share.RecipientDepartment != null
                            && share.RecipientDepartment == user.Department)),
                cancellationToken);
    }

    public async Task<bool> CanManageAsync(
        int documentId,
        int requestingUserId,
        CancellationToken cancellationToken = default)
    {
        var document = await GetActiveDocumentAsync(documentId, cancellationToken);
        if (document is null)
        {
            return false;
        }

        var user = await _context.Users
            .AsNoTracking()
            .Where(candidate => candidate.UserId == requestingUserId)
            .Select(candidate => new { candidate.Role, candidate.Department })
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null)
        {
            return false;
        }

        if (user.Role == UserRole.Administrator || document.UploadedByUserId == requestingUserId)
        {
            return true;
        }

        var ownerDepartment = await _context.Users
            .AsNoTracking()
            .Where(owner => owner.UserId == document.UploadedByUserId)
            .Select(owner => owner.Department)
            .SingleOrDefaultAsync(cancellationToken);
        if (user.Role == UserRole.TeamLead
            && !string.IsNullOrWhiteSpace(user.Department)
            && string.Equals(user.Department, ownerDepartment, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return document.ProjectId.HasValue
            && await _context.Projects
                .AsNoTracking()
                .AnyAsync(project =>
                    project.ProjectId == document.ProjectId.Value
                    && project.ProjectManagerId == requestingUserId,
                    cancellationToken);
    }

    public async Task<bool> CanUploadToProjectAsync(
        int projectId,
        int requestingUserId,
        CancellationToken cancellationToken = default)
    {
        var userRole = await _context.Users
            .AsNoTracking()
            .Where(user => user.UserId == requestingUserId)
            .Select(user => (UserRole?)user.Role)
            .SingleOrDefaultAsync(cancellationToken);
        if (userRole is null)
        {
            return false;
        }

        if (userRole == UserRole.Administrator)
        {
            return true;
        }

        return await _context.Projects
            .AsNoTracking()
            .AnyAsync(project =>
                    project.ProjectId == projectId
                    && (project.ProjectManagerId == requestingUserId
                        || project.ProjectMembers.Any(member => member.UserId == requestingUserId)),
                cancellationToken);
    }

    private Task<Document?> GetActiveDocumentAsync(int documentId, CancellationToken cancellationToken) =>
        _context.Documents
            .AsNoTracking()
            .Where(document => document.DocumentId == documentId && document.Status == DocumentStatus.Active)
            .Select(document => new Document
            {
                DocumentId = document.DocumentId,
                UploadedByUserId = document.UploadedByUserId,
                ProjectId = document.ProjectId
            })
            .SingleOrDefaultAsync(cancellationToken);
}
