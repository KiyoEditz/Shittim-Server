using AutoMapper;
using Microsoft.EntityFrameworkCore;
using BlueArchiveAPI.Services;
using Schale.Data;
using Schale.Data.GameModel;
using Schale.Data.ModelMapping;
using Schale.MX.GameLogic.DBModel;
using Schale.MX.NetworkProtocol;
using Schale.FlatData;
using Shittim_Server.Core;

namespace Shittim_Server.Core.NetworkProtocol.Handlers;

public class AttachmentHandler : ProtocolHandlerBase
{
    private readonly ISessionKeyService _sessionService;
    private readonly IMapper _mapper;

    public AttachmentHandler(
        IProtocolHandlerRegistry registry,
        ISessionKeyService sessionService,
        IMapper mapper) : base(registry)
    {
        _sessionService = sessionService;
        _mapper = mapper;
    }

    [ProtocolHandler(Protocol.Attachment_Get)]
    public async Task<AttachmentGetResponse> Get(
        SchaleDataContext db,
        AttachmentGetRequest request,
        AttachmentGetResponse response)
    {
        var account = await _sessionService.GetAuthenticatedUser(db, request.SessionKey);
        response.AccountAttachmentDB = db.GetAccountAttachments(account.ServerId).FirstMapTo(_mapper);
        return response;
    }

    [ProtocolHandler(Protocol.Attachment_EmblemList)]
    public async Task<AttachmentEmblemListResponse> EmblemList(
        SchaleDataContext db,
        AttachmentEmblemListRequest request,
        AttachmentEmblemListResponse response)
    {
        var account = await _sessionService.GetAuthenticatedUser(db, request.SessionKey);
        response.EmblemDBs = db.GetAccountEmblems(account.ServerId).ToMapList(_mapper);
        return response;
    }

    [ProtocolHandler(Protocol.Attachment_EmblemAcquire)]
    public async Task<AttachmentEmblemAcquireResponse> EmblemAcquire(
        SchaleDataContext db,
        AttachmentEmblemAcquireRequest request,
        AttachmentEmblemAcquireResponse response)
    {
        var account = await _sessionService.GetAuthenticatedUser(db, request.SessionKey);

        if (request.UniqueIds == null || request.UniqueIds.Count == 0)
        {
            response.EmblemDBs = [];
            return response;
        }

        var existingIds = db.GetAccountEmblems(account.ServerId)
            .Select(x => x.UniqueId)
            .ToHashSet();

        var emblemData = request.UniqueIds
            .Distinct()
            .Where(id => !existingIds.Contains(id))
            .Select(x => new EmblemDBServer
            {
                UniqueId = x,
                ReceiveDate = DateTime.UtcNow.Date
            }).ToList();

        if (emblemData.Count > 0)
        {
            db.AddEmblems(account.ServerId, [.. emblemData]);
            await db.SaveChangesAsync();
        }

        response.EmblemDBs = emblemData.ToMapList(_mapper);
        return response;
    }

    [ProtocolHandler(Protocol.Attachment_EmblemAttach)]
    public async Task<AttachmentEmblemAttachResponse> EmblemAttach(
        SchaleDataContext db,
        AttachmentEmblemAttachRequest request,
        AttachmentEmblemAttachResponse response)
    {
        var account = await _sessionService.GetAuthenticatedUser(db, request.SessionKey);
        var accountAttachment = db.GetAccountAttachments(account.ServerId).FirstOrDefault();

        if (accountAttachment != null)
        {
            accountAttachment.EmblemUniqueId = request.UniqueId;
            await db.SaveChangesAsync();
            response.AttachmentDB = accountAttachment.ToMap(_mapper);
        }

        return response;
    }

    [ProtocolHandler(Protocol.Attachment_StudentFrameList)]
    public async Task<AttachmentStudentFrameListResponse> StudentFrameList(
        SchaleDataContext db,
        AttachmentStudentFrameListRequest request,
        AttachmentStudentFrameListResponse response)
    {
        var account = await _sessionService.GetAuthenticatedUser(db, request.SessionKey);
        response.StudentFrameDBs = db.GetAccountStudentFrames(account.ServerId).ToMapList(_mapper);
        return response;
    }

    [ProtocolHandler(Protocol.Attachment_StudentFrameAcquire)]
    public async Task<AttachmentStudentFrameAcquireResponse> StudentFrameAcquire(
        SchaleDataContext db,
        AttachmentStudentFrameAcquireRequest request,
        AttachmentStudentFrameAcquireResponse response)
    {
        var account = await _sessionService.GetAuthenticatedUser(db, request.SessionKey);

        if (request.UniqueIds == null || request.UniqueIds.Count == 0)
        {
            response.StudentFrameDBs = [];
            return response;
        }

        var existingIds = db.GetAccountStudentFrames(account.ServerId)
            .Select(x => x.UniqueId)
            .ToHashSet();

        var frameData = request.UniqueIds
            .Distinct()
            .Where(id => !existingIds.Contains(id))
            .Select(x => new StudentFrameDBServer
            {
                UniqueId = x,
                ReceiveDate = account.GameSettings.ServerDateTime()
            }).ToList();

        if (frameData.Count > 0)
        {
            db.AddStudentFrames(account.ServerId, [.. frameData]);
            await db.SaveChangesAsync();
        }

        response.StudentFrameDBs = frameData.ToMapList(_mapper);
        return response;
    }

    [ProtocolHandler(Protocol.Attachment_StudentFrameAttach)]
    public async Task<AttachmentStudentFrameAttachResponse> StudentFrameAttach(
        SchaleDataContext db,
        AttachmentStudentFrameAttachRequest request,
        AttachmentStudentFrameAttachResponse response)
    {
        var account = await _sessionService.GetAuthenticatedUser(db, request.SessionKey);
        var accountAttachment = db.GetAccountAttachments(account.ServerId).FirstOrDefault();

        if (accountAttachment == null)
        {
            accountAttachment = new AccountAttachmentDBServer
            {
                AccountServerId = account.ServerId,
                StudentFrameUniqueId = request.UniqueId
            };
            db.AccountAttachments.Add(accountAttachment);
        }
        else
        {
            accountAttachment.StudentFrameUniqueId = request.UniqueId;
        }

        await db.SaveChangesAsync();
        response.AttachmentDB = accountAttachment.ToMap(_mapper);
        return response;
    }
}
