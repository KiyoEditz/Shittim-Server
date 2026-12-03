using BlueArchiveAPI.Services;
using Schale.Data;
using Schale.Data.GameModel;
using Schale.MX.GameLogic.DBModel;
using Schale.MX.GameLogic.Parcel;
using Schale.MX.NetworkProtocol;
using Schale.FlatData;
using Serilog;
using Shittim_Server.Core;
using Shittim_Server.Services;

namespace Shittim_Server.Core.NetworkProtocol.Handlers;

public class BillingHandler : ProtocolHandlerBase
{
    private readonly ISessionKeyService _sessionService;
    private readonly ExcelTableService _excelTableService;
    private readonly ParcelHandler _parcelHandler;

    public BillingHandler(
        IProtocolHandlerRegistry registry,
        ISessionKeyService sessionService,
        ExcelTableService excelTableService,
        ParcelHandler parcelHandler) : base(registry)
    {
        _sessionService = sessionService;
        _excelTableService = excelTableService;
        _parcelHandler = parcelHandler;
    }

    [ProtocolHandler(Protocol.Billing_PurchaseListByNexon)]
    public async Task<BillingPurchaseListByNexonResponse> PurchaseListByNexon(
        SchaleDataContext db,
        BillingPurchaseListByNexonRequest request,
        BillingPurchaseListByNexonResponse response)
    {
        var account = await _sessionService.GetAuthenticatedUser(db, request.SessionKey);

        response.CountList = [];
        response.OrderList = [];
        response.MonthlyProductList = [];
        response.BlockedProductDBs = [];
        response.GachaTicketItemIdList = [];
        response.ProductMonthlyIdInMailList = [];
        // Official's standalone response carries this (as [] when empty) and has no IsTeenage key - that's a request-side field.
        response.DailyRecordIdInMailList = [];
        
        var battlePasses = db.BattlePasses.Where(x => x.AccountServerId == account.ServerId && x.PurchaseGroupId != 0).ToList();
        response.BattlePassProductList = BuildBattlePassProductList(_excelTableService, battlePasses);
        response.BattlePassIdInMailList = [];

        return response;
    }

    internal static List<BattlePassProductPurchaseDB> BuildBattlePassProductList(
        ExcelTableService excelTableService,
        List<BattlePassDBServer> battlePasses)
    {
        var battlePassProductList = new List<BattlePassProductPurchaseDB>();
        if (battlePasses.Count == 0)
            return battlePassProductList;

        var productExcels = excelTableService.GetTable<ProductExcelT>();
        var productBattlePassExcels = excelTableService.GetTable<ProductBattlePassExcelT>();
        var battlePassInfoExcels = excelTableService.GetTable<BattlePassInfoExcelT>();
        var shopCashExcels = excelTableService.GetTable<ShopCashExcelT>();

        var legacyBattlePassProducts = productExcels
            .Where(x => x.ParcelType != null && x.ParcelType.Contains(ParcelType.ProductBattlePass))
            .ToList();

        foreach (var bp in battlePasses)
        {
            long matchedProductId = 0;

            var legacyProduct = legacyBattlePassProducts.FirstOrDefault(x =>
            {
                var idx = x.ParcelType.IndexOf(ParcelType.ProductBattlePass);
                return idx >= 0 && x.ParcelId != null && idx < x.ParcelId.Count && x.ParcelId[idx] == bp.BattlePassId;
            });

            if (legacyProduct != null)
            {
                matchedProductId = legacyProduct.Id;
            }
            else if (productBattlePassExcels.Count > 0)
            {
                var bpInfo = battlePassInfoExcels.FirstOrDefault(x => x.Id == bp.BattlePassId);
                var targetGroupIds = new HashSet<long>();
                if (bp.PurchaseGroupId > 0) targetGroupIds.Add(bp.PurchaseGroupId);
                if (bpInfo != null)
                {
                    if (bpInfo.PremiumProductGroupID > 0) targetGroupIds.Add(bpInfo.PremiumProductGroupID);
                    if (bpInfo.NormalProductGroupID > 0) targetGroupIds.Add(bpInfo.NormalProductGroupID);
                    if (bpInfo.DiscountPremiumProductGroupID > 0) targetGroupIds.Add(bpInfo.DiscountPremiumProductGroupID);
                }

                var bpProducts = productBattlePassExcels
                    .Where(x => targetGroupIds.Contains(x.BattlePassProductGroupId))
                    .ToList();

                var bpProduct = bpProducts.FirstOrDefault(x => x.StoreType == StoreType.STEAM)
                    ?? bpProducts.FirstOrDefault();

                if (bpProduct != null)
                    matchedProductId = bpProduct.Id;
            }

            if (matchedProductId == 0)
            {
                Log.Debug("[BillingHandler] No product found for BattlePassId: {BattlePassId}", bp.BattlePassId);
                continue;
            }

            var shopCash = shopCashExcels.FirstOrDefault(x => x.CashProductId == matchedProductId);
            if (shopCash == null)
            {
                Log.Debug("[BillingHandler] ShopCash not found for ProductId: {ProductId} (BattlePassId: {BattlePassId})", matchedProductId, bp.BattlePassId);
                continue;
            }

            battlePassProductList.Add(new BattlePassProductPurchaseDB
            {
                ProductId = shopCash.Id, // Billing response expects ShopCashId as ProductId
                BattlePassId = bp.BattlePassId,
                PurchaseBattlePassGroupId = bp.PurchaseGroupId
            });
            Log.Debug("[BillingHandler] Mapped BattlePassId {BattlePassId} to ShopCashId {ShopCashId} via ProductId {ProductId}",
                bp.BattlePassId, shopCash.Id, matchedProductId);
        }

        return battlePassProductList;
    }

    [ProtocolHandler(Protocol.Billing_PurchaseListByYostar)]
    public async Task<BillingPurchaseListByYostarResponse> PurchaseListByYostar(
        SchaleDataContext db,
        BillingPurchaseListByYostarRequest request,
        BillingPurchaseListByYostarResponse response)
    {
        var account = await _sessionService.GetAuthenticatedUser(db, request.SessionKey);

        response.CountList = [];
        response.OrderList = [];
        response.MonthlyProductList = [];
        response.BlockedProductDBs = [];

        var battlePasses = db.BattlePasses.Where(x => x.AccountServerId == account.ServerId && x.PurchaseGroupId != 0).ToList();
        response.BattlePassProductList = BuildBattlePassProductList(_excelTableService, battlePasses);

        return response;
    }

    // there is no billing backend to hand the order to, so the ShopCashId doubles as the order id and TransactionEnd grants straight off it
    [ProtocolHandler(Protocol.Billing_TransactionStartByYostar)]
    public async Task<BillingTransactionStartByYostarResponse> TransactionStartByYostar(
        SchaleDataContext db,
        BillingTransactionStartByYostarRequest request,
        BillingTransactionStartByYostarResponse response)
    {
        await _sessionService.GetAuthenticatedUser(db, request.SessionKey);

        response.PurchaseCount = 1;
        response.PurchaseResetDate = DateTime.MinValue;
        response.PurchaseOrderId = request.ShopCashId;
        response.PurchaseServerTag = PurchaseServerTag.Production;

        return response;
    }

    [ProtocolHandler(Protocol.Billing_TransactionEndByYostar)]
    public async Task<BillingTransactionEndByYostarResponse> TransactionEndByYostar(
        SchaleDataContext db,
        BillingTransactionEndByYostarRequest request,
        BillingTransactionEndByYostarResponse response)
    {
        var account = await _sessionService.GetAuthenticatedUser(db, request.SessionKey);

        response.CountList = [];
        response.MonthlyProductList = [];
        response.BattlePassProductList = [];

        if (request.EndType != BillingTransactionEndType.Success)
            return response;

        var shopCash = _excelTableService.GetTable<ShopCashExcelT>().FirstOrDefault(x => x.Id == request.PurchaseOrderId);
        var product = shopCash == null ? null : _excelTableService.GetTable<ProductExcelT>().FirstOrDefault(x => x.Id == shopCash.CashProductId);
        if (product == null)
            return response;

        var parcelTypes = product.ParcelType ?? [];
        var parcelIds = product.ParcelId ?? [];
        var parcelAmounts = product.ParcelAmount ?? [];

        var parcels = new List<ParcelInfo>();
        for (int i = 0; i < parcelTypes.Count; i++)
        {
            parcels.Add(new ParcelInfo
            {
                Key = new ParcelKeyPair { Type = parcelTypes[i], Id = parcelIds[i] },
                Amount = parcelAmounts[i]
            });
        }

        var parcelResultDB = new ParcelResultDB();
        await _parcelHandler.BuildParcel(db, account, parcels, parcelResultDB);

        response.ParcelResult = parcelResultDB;
        response.PurchaseCount = 1;
        response.CountList = [new PurchaseCountDB
        {
            ShopCashId = shopCash.Id,
            PurchaseCount = 1,
            ResetDate = DateTime.MinValue,
            PurchaseDate = account.GameSettings.ServerDateTime(),
            ManualResetDate = null
        }];

        return response;
    }

    [ProtocolHandler(Protocol.Billing_PurchaseFreeProduct)]
    public async Task<BillingPurchaseFreeProductResponse> PurchaseFreeProduct(
        SchaleDataContext db,
        BillingPurchaseFreeProductRequest request,
        BillingPurchaseFreeProductResponse response)
    {
        var account = await _sessionService.GetAuthenticatedUser(db, request.SessionKey);

        var shopCashExcels = _excelTableService.GetTable<ShopCashExcelT>();
        var productExcels = _excelTableService.GetTable<ProductExcelT>();

        var shopCash = shopCashExcels.FirstOrDefault(x => x.Id == request.ShopCashId);
        if (shopCash == null)
        {
            response.PurchaseProduct = new();
            response.ParcelResult = new();
            return response;
        }

        var product = productExcels.FirstOrDefault(x => x.Id == shopCash.CashProductId);
        if (product == null)
        {
            response.PurchaseProduct = new();
            response.ParcelResult = new();
            return response;
        }

        var parcelTypes = product.ParcelType ?? [];
        var parcelIds = product.ParcelId ?? [];
        var parcelAmounts = product.ParcelAmount ?? [];

        var parcels = new List<ParcelInfo>();
        for (int i = 0; i < parcelTypes.Count; i++)
        {
            parcels.Add(new ParcelInfo
            {
                Key = new ParcelKeyPair { Type = parcelTypes[i], Id = parcelIds[i] },
                Amount = parcelAmounts[i]
            });
        }

        var parcelResultDB = new ParcelResultDB();
        var parcelResult = await _parcelHandler.BuildParcel(db, account, parcels, parcelResultDB);

        response.ParcelResult = parcelResultDB;
        response.PurchaseProduct = new PurchaseCountDB
        {
            ShopCashId = request.ShopCashId,
            PurchaseCount = 1,
            ResetDate = DateTime.MinValue,
            PurchaseDate = account.GameSettings.ServerDateTime(),
            ManualResetDate = null
        };

        return response;
    }

    [ProtocolHandler(Protocol.Billing_CheckConditionCashShopGoods)]
    public async Task<BillingCheckConditionCashGoodsResponse> CheckConditionCashShopGoods(
        SchaleDataContext db,
        BillingCheckConditionCashGoodsRequest request,
        BillingCheckConditionCashGoodsResponse response)
    {
        // Always allow
        response.result = true;
        return response;
    }

    [ProtocolHandler(Protocol.Billing_PurchaseCashShopVerifyByNexon)]
    public async Task<BillingPurchaseCashShopVerifyByNexonResponse> PurchaseCashShopVerifyByNexon(
        SchaleDataContext db,
        BillingPurchaseCashShopVerifyByNexonRequest request,
        BillingPurchaseCashShopVerifyByNexonResponse response)
    {
        var account = await _sessionService.GetAuthenticatedUser(db, request.SessionKey);
        
        var shopCashExcels = _excelTableService.GetTable<ShopCashExcelT>();
        var productExcels = _excelTableService.GetTable<ProductExcelT>();

        var shopCash = shopCashExcels.FirstOrDefault(x => x.Id == request.ShopCashId);
        if (shopCash == null)
            return response;

        var product = productExcels.FirstOrDefault(x => x.Id == shopCash.CashProductId);
        if (product == null)
            return response;

        var parcelTypes = product.ParcelType ?? [];
        var parcelIds = product.ParcelId ?? [];
        var parcelAmounts = product.ParcelAmount ?? [];

        var parcels = new List<ParcelInfo>();
        for (int i = 0; i < parcelTypes.Count; i++)
        {
            parcels.Add(new ParcelInfo
            {
                Key = new ParcelKeyPair { Type = parcelTypes[i], Id = parcelIds[i] },
                Amount = parcelAmounts[i]
            });
        }

        var parcelResultDB = new ParcelResultDB();
        var parcelResult = await _parcelHandler.BuildParcel(db, account, parcels, parcelResultDB);

        response.ParcelResult = parcelResultDB;
        response.PurchaseCount = 1;
        
        // Basic response fields to satisfy client
        response.shopId = request.ShopCashId.ToString();
        response.currency = request.CurrencyCode ?? "USD";
        response.itemPrice = request.CurrencyValue;

        // Update history skipped (no table)
        await db.SaveChangesAsync();

        return response;
    }

    // Nexon validate/finish run over the stamp web endpoints (the client's BillingValidateNexonResponse is that JSON), so this gateway pair is dead in the retail client.
    [ProtocolHandler(Protocol.Billing_ValidateByNexon)]
    public async Task<BillingValidateByNexonResponse> ValidateByNexon(
        SchaleDataContext db,
        BillingValidateByNexonRequest request,
        BillingValidateByNexonResponse response)
    {
        await _sessionService.GetAuthenticatedUser(db, request.SessionKey);
        return response;
    }

    [ProtocolHandler(Protocol.Billing_FinishByNexon)]
    public async Task<BillingFinishByNexonResponse> FinishByNexon(
        SchaleDataContext db,
        BillingFinishByNexonRequest request,
        BillingFinishByNexonResponse response)
    {
        await _sessionService.GetAuthenticatedUser(db, request.SessionKey);
        return response;
    }
}
