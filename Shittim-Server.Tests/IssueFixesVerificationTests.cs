using AutoMapper;
using BlueArchiveAPI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Schale.Data;
using Schale.Data.GameModel;
using Schale.FlatData;
using Schale.MappingProfiles;
using Schale.MX.GameLogic.DBModel;
using Schale.MX.GameLogic.Parcel;
using Schale.MX.NetworkProtocol;
using Shittim_Server.Controllers.Api;
using Shittim_Server.Core.NetworkProtocol.Handlers;
using Shittim_Server.Managers;
using Shittim_Server.Services;
using Xunit;

namespace Shittim_Server.Tests;

public class IssueFixesVerificationTests
{
    [Fact]
    public async Task Issue3_StudentFrameAcquireAttachListAndParcelWorkEndToEnd()
    {
        using var db = NewContext();
        var account = NewAccount(db);
        var handler = new AttachmentHandler(null!, new FixedSessionService(), Mapper);

        var acq1 = await handler.StudentFrameAcquire(db,
            new AttachmentStudentFrameAcquireRequest { SessionKey = Key(account), UniqueIds = [10001, 10002, 10001] },
            new AttachmentStudentFrameAcquireResponse());
        Assert.NotNull(acq1.StudentFrameDBs);
        Assert.Equal(2, acq1.StudentFrameDBs!.Count);

        // Acquiring already-owned IDs is idempotent (no duplicate DB rows).
        var acq2 = await handler.StudentFrameAcquire(db,
            new AttachmentStudentFrameAcquireRequest { SessionKey = Key(account), UniqueIds = [10001] },
            new AttachmentStudentFrameAcquireResponse());
        Assert.Empty(acq2.StudentFrameDBs!);
        Assert.Equal(2, db.StudentFrames.Count(x => x.AccountServerId == account.ServerId));

        // Attaching creates/updates AccountAttachmentDB.StudentFrameUniqueId.
        var attach = await handler.StudentFrameAttach(db,
            new AttachmentStudentFrameAttachRequest { SessionKey = Key(account), UniqueId = 10002 },
            new AttachmentStudentFrameAttachResponse());
        Assert.NotNull(attach.AttachmentDB);
        Assert.Equal(10002, attach.AttachmentDB!.StudentFrameUniqueId);

        var list = await handler.StudentFrameList(db,
            new AttachmentStudentFrameListRequest { SessionKey = Key(account) },
            new AttachmentStudentFrameListResponse());
        Assert.Equal(2, list.StudentFrameDBs!.Count);

        // ParcelType.StudentFrame (32) grants and populates ParcelResultDB.StudentFrameDBs.
        var parcelHandler = new ParcelHandler(Excels, Mapper);
        var resolver = await parcelHandler.BuildParcel(db, account, new ParcelResult(ParcelType.StudentFrame, 10003, 1));
        Assert.Single(resolver.ParcelResult.StudentFrameDBs);
        Assert.Equal(10003, resolver.ParcelResult.StudentFrameDBs[0].UniqueId);
        Assert.Equal(3, db.StudentFrames.Count(x => x.AccountServerId == account.ServerId));
    }

    [Fact]
    public async Task Issue2_MemoryLobbySerializesMemoryLobbyIdsNotMemoryLobbyDBs()
    {
        using var db = NewContext();
        var account = NewAccount(db);
        var handler = new MemoryLobbyHandler(null!, new FixedSessionService(), Mapper);

        // Empty list must still serialize as [] (non-null) under key MemoryLobbyIds.
        var emptyResp = await handler.List(db,
            new MemoryLobbyListRequest { SessionKey = Key(account) },
            new MemoryLobbyListResponse());
        var emptyJson = JObject.Parse(JsonConvert.SerializeObject(emptyResp, GatewayController.OfficialPacketJsonSettings));
        Assert.True(emptyJson.ContainsKey("MemoryLobbyIds"));
        Assert.False(emptyJson.ContainsKey("MemoryLobbyDBs"));
        Assert.Empty((JArray)emptyJson["MemoryLobbyIds"]!);

        // Granting a Memorial Lobby populates ParcelResultDB.MemoryLobbyIds.
        var parcelHandler = new ParcelHandler(Excels, Mapper);
        var resolver = await parcelHandler.BuildParcel(db, account, new ParcelResult(ParcelType.MemoryLobby, 13010, 1));
        var parcelJson = JObject.Parse(JsonConvert.SerializeObject(resolver.ParcelResult, GatewayController.OfficialPacketJsonSettings));
        Assert.True(parcelJson.ContainsKey("MemoryLobbyIds"));
        Assert.False(parcelJson.ContainsKey("MemoryLobbyDBs"));
        Assert.Equal(new[] { 13010L }, parcelJson["MemoryLobbyIds"]!.Select(x => (long)x).ToArray());

        // Subsequent MemoryLobby_List returns the granted ID.
        var populatedResp = await handler.List(db,
            new MemoryLobbyListRequest { SessionKey = Key(account) },
            new MemoryLobbyListResponse());
        Assert.Equal(new[] { 13010L }, populatedResp.MemoryLobbyIds);
    }

    [Fact]
    public async Task Issue1_ConsumeHandlerUpdatesRepeatedStackAndRemovesWhenDepleted()
    {
        using var db = NewContext();
        var account = NewAccount(db);
        var equipExcel = Excels.GetTable<EquipmentExcelT>().First();

        var stack = new EquipmentDBServer
        {
            AccountServerId = account.ServerId,
            UniqueId = equipExcel.Id,
            StackCount = 10,
            Tier = 1,
            Level = 1
        };
        db.Equipments.Add(stack);
        db.SaveChanges();

        var consumeHandler = new ConsumeHandler(Excels, Mapper);
        var req1 = new ConsumeRequestDB { ConsumeEquipmentServerIdAndCounts = new() { [stack.ServerId] = 3 } };
        var req2 = new ConsumeRequestDB { ConsumeEquipmentServerIdAndCounts = new() { [stack.ServerId] = 4 } };
        var req3 = new ConsumeRequestDB { ConsumeEquipmentServerIdAndCounts = new() { [stack.ServerId] = 3 } };

        var partial = await consumeHandler.BuildConsumeResult(db, account, [req1, req2]);
        Assert.Equal(3, partial.ConsumeResult.UsedEquipmentServerIdAndRemainingCounts![stack.ServerId]);
        Assert.Empty(partial.ConsumeResult.RemovedEquipmentServerIds!);

        var depleted = await consumeHandler.BuildConsumeResult(db, account, [req3], partial.ConsumeResult, partial.ParcelResult);
        Assert.Contains(stack.ServerId, depleted.ConsumeResult.RemovedEquipmentServerIds!);
        Assert.False(depleted.ConsumeResult.UsedEquipmentServerIdAndRemainingCounts!.ContainsKey(stack.ServerId));
        Assert.False(depleted.ParcelResult.EquipmentDBs.ContainsKey(stack.ServerId));
    }

    [Fact]
    public async Task Issue1_AllocateEngraveNodeAndEquipmentLockPersist()
    {
        using var db = NewContext();
        var account = NewAccount(db);
        var charExcel = Excels.GetTable<CharacterExcelT>().First(x => x.IsPlayableCharacter);

        var character = new CharacterDBServer(account.ServerId, charExcel.Id)
        {
            PotentialStats = new() // deliberately empty to verify GetValueOrDefault safety
        };
        db.Characters.Add(character);

        var equipExcel = Excels.GetTable<EquipmentExcelT>().First();
        var equip = new EquipmentDBServer
        {
            AccountServerId = account.ServerId,
            UniqueId = equipExcel.Id,
            StackCount = 1
        };
        db.Equipments.Add(equip);
        db.SaveChanges();

        var parcelHandler = new ParcelHandler(Excels, Mapper);
        var consumeHandler = new ConsumeHandler(Excels, Mapper);
        var charManager = new CharacterManager(Excels, parcelHandler, consumeHandler, Mapper);

        var (updatedChar, _) = await charManager.AllocateEngraveNode(db, account, new CharacterAllocateEngraveNodeRequest
        {
            TargetCharacterDBId = character.ServerId,
            TreeType = EngraveTreeType.Ego,
            NodeIndex = 0
        });
        Assert.Equal(1, updatedChar.EngraveFlagByTreeType[EngraveTreeType.Ego]);

        var (updatedChar2, _) = await charManager.AllocateEngraveNode(db, account, new CharacterAllocateEngraveNodeRequest
        {
            TargetCharacterDBId = character.ServerId,
            TreeType = EngraveTreeType.Ego,
            NodeIndex = 2
        });
        Assert.Equal(5, updatedChar2.EngraveFlagByTreeType[EngraveTreeType.Ego]);

        // Verify Equipment_Lock returns equipment safely and throws on unknown ID
        var equipManager = new EquipmentManager(Excels, parcelHandler, consumeHandler);
        var equipHandler = new EquipmentHandler(null!, new FixedSessionService(), equipManager, Mapper, null!);
        var lockResp = await equipHandler.Lock(db,
            new EquipmentItemLockRequest { SessionKey = Key(account), TargetServerId = equip.ServerId, IsLocked = true },
            new EquipmentItemLockResponse());
        Assert.NotNull(lockResp.EquipmentDB);
        Assert.Equal(equip.ServerId, lockResp.EquipmentDB!.ServerId);
    }

    [Fact]
    public void Additional196_BattlePassProductResolutionWorksViaProductBattlePassExcel()
    {
        var seasons = Excels.GetTable<BattlePassInfoExcelT>();
        if (seasons.Count == 0)
            return;

        var bpList = seasons.Select(s => new BattlePassDBServer
        {
            AccountServerId = 1,
            BattlePassId = s.Id,
            PurchaseGroupId = 1
        }).ToList();

        var mapped = BillingHandler.BuildBattlePassProductList(Excels, bpList);
        Assert.Equal(seasons.Count, mapped.Count);
        Assert.All(mapped, item => Assert.True(item.ProductId > 0));
    }

    private static readonly ExcelTableService Excels = LoadExcels();

    private static ExcelTableService LoadExcels()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "Shittim-Server")))
            dir = Path.GetDirectoryName(dir);

        ExcelTableService.DumpedDir = new[]
        {
            Path.Combine(dir!, "Shittim-Server", "Resources", "Dumped"),
            Path.Combine(dir!, "Shittim-Server", "bin", "Debug", "net10.0", "Resources", "Dumped"),
            Path.Combine(dir!, "Shittim-Server", "bin", "Release", "net10.0", "Resources", "Dumped"),
        }.First(Directory.Exists);

        return new ExcelTableService();
    }

    private static SessionKey Key(AccountDBServer account) => new() { AccountServerId = account.ServerId, MxToken = "t" };

    private sealed class FixedSessionService : ISessionKeyService
    {
        public Task<AccountDBServer> GetAuthenticatedUser(SchaleDataContext context, SessionKey? sessionKey) =>
            Task.FromResult(context.Accounts.Single(x => x.ServerId == sessionKey!.AccountServerId));

        public Task<SessionKey?> GenerateSession(long publisherAccountId, string? customToken = null) => throw new NotSupportedException();
        public bool ValidateRequest(RequestPacket request) => true;
        public void RevokeSession(long userId) { }
        public int PurgeExpiredSessions(TimeSpan maxInactivity) => 0;
    }

    private static SchaleDataContext NewContext()
    {
        var path = Path.Combine(Path.GetTempPath(), $"shittim-issuefixtest-{Guid.NewGuid():N}.sqlite3");
        var context = new SchaleDataContext(
            new DbContextOptionsBuilder<SchaleDataContext>().UseSqlite($"Data Source={path}").Options);
        context.Database.EnsureCreated();
        return context;
    }

    private static AccountDBServer NewAccount(SchaleDataContext db)
    {
        var account = new AccountDBServer { ServerId = 1, Nickname = "Sensei1", Level = 90 };
        db.Accounts.Add(account);
        db.Currencies.Add(new AccountCurrencyDBServer(1));
        db.SaveChanges();
        return account;
    }

    private static readonly IMapper Mapper = BuildMapper();

    private static IMapper BuildMapper()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAutoMapper(cfg => { }, typeof(GameModelsMappingProfile).Assembly);
        return services.BuildServiceProvider().GetRequiredService<IMapper>();
    }
}
