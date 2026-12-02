using ContosoDashboard.Data;
using ContosoDashboard.Models;
using ContosoDashboard.Services;
using ContosoDashboard.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ContosoDashboard.Tests.Services;

public sealed class DocumentAuthorizationServiceTests : IAsyncLifetime
{
    private readonly LocalDbFixture _fixture = new();

    public Task InitializeAsync() => _fixture.InitializeAsync();

    public Task DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task OwnerAndCurrentDepartmentTeamLeadCanReadAndManagePersonalDocument()
    {
        await using var context = await CreateInitializedContextAsync();
        var documentId = await AddDocumentAsync(context, projectId: null);
        var authorization = new DocumentAuthorizationService(context);

        Assert.True(await authorization.CanReadAsync(documentId, requestingUserId: 4));
        Assert.True(await authorization.CanManageAsync(documentId, requestingUserId: 4));
        Assert.True(await authorization.CanReadAsync(documentId, requestingUserId: 3));
        Assert.True(await authorization.CanManageAsync(documentId, requestingUserId: 3));
        Assert.False(await authorization.CanReadAsync(documentId, requestingUserId: 2));
    }

    [Fact]
    public async Task ProjectManagerAndCurrentProjectMemberHaveDifferentManagementRights()
    {
        await using var context = await CreateInitializedContextAsync();
        var outsider = new User
        {
            Email = "marketing.member@contoso.com",
            DisplayName = "Marketing Member",
            Department = "Marketing",
            Role = UserRole.Employee
        };
        context.Users.Add(outsider);
        await context.SaveChangesAsync();
        context.ProjectMembers.Add(new ProjectMember
        {
            ProjectId = 1,
            UserId = outsider.UserId,
            Role = "Contributor"
        });
        var documentId = await AddDocumentAsync(context, projectId: 1);
        await context.SaveChangesAsync();
        var authorization = new DocumentAuthorizationService(context);

        Assert.True(await authorization.CanReadAsync(documentId, requestingUserId: 2));
        Assert.True(await authorization.CanManageAsync(documentId, requestingUserId: 2));
        Assert.True(await authorization.CanUploadToProjectAsync(1, requestingUserId: 2));
        Assert.True(await authorization.CanReadAsync(documentId, outsider.UserId));
        Assert.False(await authorization.CanManageAsync(documentId, outsider.UserId));
        Assert.True(await authorization.CanUploadToProjectAsync(1, outsider.UserId));
        Assert.True(await authorization.CanReadAsync(documentId, requestingUserId: 1));
        Assert.True(await authorization.CanManageAsync(documentId, requestingUserId: 1));
        Assert.True(await authorization.CanUploadToProjectAsync(1, requestingUserId: 1));
    }

    [Fact]
    public async Task ExplicitUserAndCurrentDepartmentSharesGrantReadOnlyAccess()
    {
        await using var context = await CreateInitializedContextAsync();
        var recipient = new User
        {
            Email = "shared@contoso.com",
            DisplayName = "Shared Recipient",
            Department = "Marketing",
            Role = UserRole.Employee
        };
        context.Users.Add(recipient);
        await context.SaveChangesAsync();
        var documentId = await AddDocumentAsync(context, projectId: null);
        context.DocumentShares.Add(new DocumentShare
        {
            DocumentId = documentId,
            GrantedByUserId = 4,
            RecipientUserId = recipient.UserId
        });
        await context.SaveChangesAsync();
        var authorization = new DocumentAuthorizationService(context);

        Assert.True(await authorization.CanReadAsync(documentId, recipient.UserId));
        Assert.False(await authorization.CanManageAsync(documentId, recipient.UserId));

        context.DocumentShares.Add(new DocumentShare
        {
            DocumentId = documentId,
            GrantedByUserId = 4,
            RecipientDepartment = "Marketing"
        });
        await context.SaveChangesAsync();
        recipient.Department = "Sales";
        await context.SaveChangesAsync();

        Assert.True(await authorization.CanReadAsync(documentId, recipient.UserId));
        context.DocumentShares.RemoveRange(context.DocumentShares.Where(share =>
            share.DocumentId == documentId && share.RecipientUserId == recipient.UserId));
        await context.SaveChangesAsync();
        Assert.False(await authorization.CanReadAsync(documentId, recipient.UserId));
    }

    [Fact]
    public async Task PendingDeletionDocumentIsNotAccessibleEvenToOwnerOrAdministrator()
    {
        await using var context = await CreateInitializedContextAsync();
        var documentId = await AddDocumentAsync(context, projectId: null);
        var document = await context.Documents.SingleAsync(item => item.DocumentId == documentId);
        document.Status = DocumentStatus.DeletionPending;
        await context.SaveChangesAsync();
        var authorization = new DocumentAuthorizationService(context);

        Assert.False(await authorization.CanReadAsync(documentId, requestingUserId: 4));
        Assert.False(await authorization.CanManageAsync(documentId, requestingUserId: 4));
        Assert.False(await authorization.CanReadAsync(documentId, requestingUserId: 1));
    }

    private async Task<ApplicationDbContext> CreateInitializedContextAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(_fixture.ConnectionString)
            .Options;
        var context = new ApplicationDbContext(options);
        await new DatabaseBootstrapper(context, NullLogger<DatabaseBootstrapper>.Instance).InitializeAsync();
        return context;
    }

    private static async Task<int> AddDocumentAsync(ApplicationDbContext context, int? projectId)
    {
        var document = new Document
        {
            Title = "Authorization test",
            Category = "Project Documents",
            OriginalFileName = "authorization.pdf",
            FilePath = "4/personal/0123456789abcdef0123456789abcdef.pdf",
            FileType = "application/pdf",
            FileSize = 10,
            UploadedByUserId = 4,
            ProjectId = projectId
        };
        context.Documents.Add(document);
        await context.SaveChangesAsync();
        return document.DocumentId;
    }
}
