namespace Rems.Web.Models;

public sealed record BrandingDto(
    string ProductName,
    string ProductShortName,
    string Tagline,
    string PrimaryColor,
    string AccentColor,
    string? LogoUrl,
    string? SupportEmail);

public sealed record LoginResponse(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    Guid UserId,
    string Email,
    string DisplayName,
    string? JobTitle,
    bool IsSystemAdmin,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Modules,
    IReadOnlyList<string> Permissions,
    BrandingDto Branding);

public sealed record MeDto(
    Guid Id,
    string Email,
    string DisplayName,
    string? JobTitle,
    bool IsSystemAdmin,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Modules,
    IReadOnlyList<string> Permissions,
    BrandingDto Profile)
{
    public bool Can(string permission) => IsSystemAdmin || Permissions.Contains(permission);
}

public sealed record NavigationItem(string Code, string ShortCode, string Name, string Icon, string Route, int SortOrder);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public sealed record ChartPoint(string Label, int Value);

public sealed record DashboardDto(
    int Developments,
    int Plots,
    int AvailablePlots,
    int ReservedPlots,
    int SoldPlots,
    int ActiveReservations,
    int Leads,
    int OpenLeads,
    int WonLeads,
    decimal PipelineValue,
    IReadOnlyList<ChartPoint> PlotsByStatus,
    IReadOnlyList<ChartPoint> LeadsByStatus,
    int Customers = 0,
    int ActiveCustomers = 0,
    int PendingKyc = 0);

public sealed record DevelopmentDto(
    Guid Id,
    string Code,
    string Name,
    string City,
    string? Region,
    string? AddressLine,
    string? Description,
    string Status,
    decimal? Latitude,
    decimal? Longitude,
    string? BoundaryGeoJson,
    int PlotCount,
    int AvailablePlots);

public sealed record PlotDto(
    Guid Id,
    Guid DevelopmentId,
    string DevelopmentName,
    string PlotNumber,
    string PlotType,
    decimal AreaSqm,
    decimal Price,
    string Currency,
    string Status,
    string? Facing,
    decimal? CentroidLatitude,
    decimal? CentroidLongitude,
    string? GeometryGeoJson,
    string? Notes,
    Guid? ActiveReservationId,
    DateTimeOffset? ReservationExpiresAt);

public sealed record ReservationDto(
    Guid Id,
    string Reference,
    Guid PlotId,
    string PlotNumber,
    string DevelopmentName,
    string CustomerName,
    string CustomerEmail,
    string CustomerPhone,
    string Status,
    DateTimeOffset ReservedAt,
    DateTimeOffset ExpiresAt,
    decimal DepositAmount,
    string Currency,
    string? Notes,
    string? Source);

public sealed record LeadDto(
    Guid Id,
    string FullName,
    string? Email,
    string? Phone,
    string Source,
    string Status,
    int Score,
    string? Interest,
    decimal? BudgetMin,
    decimal? BudgetMax,
    string Currency,
    bool MarketingConsent,
    Guid? ConvertedCustomerId,
    string? Notes,
    DateTimeOffset CreatedAt);

public sealed record ActivityDto(
    Guid Id,
    Guid LeadId,
    string LeadName,
    string Type,
    string Subject,
    string? Notes,
    DateTimeOffset? DueAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset CreatedAt);

public sealed record UserSummaryDto(
    Guid Id,
    string Email,
    string DisplayName,
    string? JobTitle,
    bool IsActive,
    bool IsSystemAdmin,
    DateTimeOffset? LastLoginAt,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Modules);

public sealed record PermissionGrantDto(string PermissionCode, string Effect, DateTimeOffset? ExpiresAt, string? Reason);

public sealed record UserDetailDto(
    Guid Id,
    string Email,
    string DisplayName,
    string? JobTitle,
    string? PhoneNumber,
    bool IsActive,
    bool IsSystemAdmin,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Modules,
    IReadOnlyList<PermissionGrantDto> DirectPermissions);

public sealed record RoleDto(
    Guid Id,
    string Code,
    string Name,
    string Description,
    bool IsSystem,
    bool IsActive,
    int UserCount,
    int PermissionCount,
    IReadOnlyList<string> Modules);

public sealed record ModuleDto(
    string Code,
    string ShortCode,
    string Name,
    string Description,
    string Icon,
    string Route,
    int SortOrder,
    bool IsCore);

public sealed record PermissionDto(string Code, string ModuleCode, string Resource, string Action, string Description);

public sealed record ProfileDto(
    string ProductName,
    string ProductShortName,
    string Tagline,
    string PrimaryColor,
    string AccentColor,
    string? LogoUrl,
    string? SupportEmail,
    string DefaultLocale,
    string TimeZone,
    int FiscalYearStartMonth,
    bool RequireExplicitModuleAssignment,
    DateTimeOffset? UpdatedAt);

public sealed record AuditEntryDto(
    long Id,
    DateTimeOffset OccurredAt,
    string? UserEmail,
    string Action,
    string EntityName,
    string? EntityId,
    string? ModuleCode,
    string? ChangedColumns,
    string? IpAddress,
    string? CorrelationId,
    string RowHash);

public sealed record AuditVerificationDto(bool IsIntact, long CheckedRows, long? FirstBrokenId, string Message);

public sealed record ApiProblem(string? Title, string? Detail, string? Code, Dictionary<string, string[]>? Errors);

// ----- Customers (CRM-Plus) ---------------------------------------------------

public sealed record CustomerListItemDto(
    Guid Id,
    string Number,
    string DisplayName,
    string Type,
    string? Email,
    string? Phone,
    string? City,
    string? Country,
    string KycStatus,
    string Status,
    string RiskRating,
    int HealthScore,
    string? Owner,
    DateTimeOffset CreatedAt);

public sealed record CustomerDto(
    Guid Id,
    string Number,
    string Type,
    string DisplayName,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? RegistrationNumber,
    string? Email,
    string? Phone,
    string? WhatsApp,
    string? AlternatePhone,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Nationality,
    string? Occupation,
    string? Employer,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? Country,
    string? PostalCode,
    string? IdentificationType,
    string? IdentificationNumber,
    DateOnly? IdentificationExpiry,
    string? TaxId,
    string? Bvn,
    string KycStatus,
    string RiskRating,
    string Status,
    string? StatusReason,
    Guid? OwnerUserId,
    string? Source,
    decimal CreditLimit,
    string Currency,
    int HealthScore,
    string ChurnRisk,
    bool ConsentMarketing,
    string? PreferredChannel,
    string? PreferredLanguage,
    string? TimeZone,
    string? Notes,
    string? Tags,
    bool SensitiveVisible,
    DateTimeOffset CreatedAt);

public sealed record CustomerSummaryDto(int Total, int Active, int Onboarding, int KycVerified, int AtRisk);

public sealed record KycDocumentDto(
    Guid Id,
    Guid CustomerId,
    string DocumentType,
    string Status,
    string? Reference,
    string? FileName,
    DateOnly? IssuedAt,
    DateOnly? ExpiresAt,
    Guid? VerifiedBy,
    DateTimeOffset? VerifiedAt,
    string? RejectionReason,
    string? Notes,
    DateTimeOffset CreatedAt);

public sealed record InteractionDto(
    Guid Id,
    Guid CustomerId,
    string Channel,
    string Direction,
    string Subject,
    string? Notes,
    string? Outcome,
    int? DurationMinutes,
    DateTimeOffset OccurredAt,
    DateTimeOffset? FollowUpAt,
    Guid? OwnerUserId,
    DateTimeOffset CreatedAt);

public sealed record LinkedLeadDto(
    Guid Id,
    string Name,
    string? Email,
    string? Phone,
    string Status,
    string? Source,
    DateTimeOffset? ConvertedAt);

public sealed record LinkedReservationDto(
    Guid Id,
    string Reference,
    string PlotNumber,
    string DevelopmentName,
    string Status,
    DateTimeOffset ExpiresAt,
    decimal DepositAmount,
    string Currency);

public sealed record CustomerStatsDto(int Interactions, int OpenFollowUps, int ActiveReservations, int LinkedLeads);

public sealed record Customer360Dto(
    CustomerDto Customer,
    IReadOnlyList<KycDocumentDto> KycDocuments,
    IReadOnlyList<InteractionDto> RecentInteractions,
    IReadOnlyList<LinkedLeadDto> Leads,
    IReadOnlyList<LinkedReservationDto> Reservations,
    CustomerStatsDto Stats);

// ----- Sales / Revenue Operations (SOR) --------------------------------------

public sealed record SalesChartPointDto(string Label, decimal Value);

public sealed record SalesCustomerOptionDto(Guid Id, string Number, string DisplayName, string? Email);

public sealed record SalesDevelopmentOptionDto(Guid Id, string Code, string Name);

public sealed record SalesPlotOptionDto(
    Guid Id,
    Guid DevelopmentId,
    string PlotNumber,
    decimal Price,
    string Currency,
    string Status,
    string DevelopmentName);

public sealed record SalesUserOptionDto(Guid Id, string DisplayName, string Email, string? JobTitle);

public sealed record RepPerformanceDto(Guid? RepId, string Name, int Contracts, decimal Value);

public sealed record DevelopmentPerformanceDto(Guid DevelopmentId, string Name, int Contracts, decimal Value);

public sealed record SalesDashboardDto(
    int TotalQuotes,
    int OpenQuotes,
    decimal QuotedValue,
    int TotalContracts,
    int ActiveContracts,
    decimal ContractedValue,
    decimal Collected,
    decimal Outstanding,
    int OverdueInstalments,
    decimal OverdueValue,
    int CancelledContracts,
    decimal AverageContractValue,
    decimal TargetAmount,
    decimal TargetAchieved,
    decimal TargetAttainment,
    IReadOnlyList<SalesChartPointDto> ContractsByStatus,
    IReadOnlyList<SalesChartPointDto> MonthlyBookings,
    IReadOnlyList<RepPerformanceDto> Leaderboard,
    IReadOnlyList<DevelopmentPerformanceDto> TopDevelopments);

public sealed record QuoteLineDto(
    Guid Id,
    string Description,
    string ItemType,
    Guid? ReferenceId,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountPercent,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal LineTotal,
    int SortOrder);

public sealed record QuoteListItemDto(
    Guid Id,
    string Number,
    Guid? CustomerId,
    string CustomerName,
    Guid? LeadId,
    Guid DevelopmentId,
    string DevelopmentName,
    Guid? PlotId,
    string? PlotNumber,
    DateOnly Date,
    DateOnly ValidUntil,
    string Currency,
    decimal Total,
    string Status,
    string? SalesRep,
    DateTimeOffset CreatedAt);

public sealed record QuoteDto(
    Guid Id,
    string Number,
    Guid? CustomerId,
    string CustomerName,
    Guid? LeadId,
    Guid DevelopmentId,
    string DevelopmentName,
    Guid? PlotId,
    string? PlotNumber,
    DateOnly Date,
    DateOnly ValidUntil,
    string Currency,
    decimal SubTotal,
    decimal DiscountTotal,
    decimal TaxTotal,
    decimal Total,
    string Status,
    Guid? SalesRepId,
    string? SalesRep,
    string? Terms,
    string? Notes,
    DateTimeOffset? SentAt,
    DateTimeOffset? AcceptedAt,
    string? RejectionReason,
    IReadOnlyList<QuoteLineDto> Lines,
    DateTimeOffset CreatedAt);

public sealed record QuoteConversionDto(Guid QuoteId, Guid ContractId, string ContractNumber);

public sealed record ContractLineDto(
    Guid Id,
    string Description,
    string ItemType,
    Guid? ReferenceId,
    decimal Quantity,
    decimal UnitPrice,
    decimal Discount,
    decimal TaxAmount,
    decimal LineTotal,
    int SortOrder);

public sealed record ContractListItemDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerName,
    Guid DevelopmentId,
    string DevelopmentName,
    Guid? PlotId,
    string? PlotNumber,
    string Type,
    string Status,
    DateOnly ContractDate,
    DateOnly? EffectiveDate,
    string Currency,
    decimal ContractValue,
    decimal DepositAmount,
    bool DepositPaid,
    decimal AmountPaid,
    decimal Balance,
    bool HasPaymentPlan,
    string? SalesRep,
    DateTimeOffset CreatedAt);

public sealed record InstalmentDto(
    Guid Id,
    Guid ContractId,
    int Number,
    DateOnly DueDate,
    decimal AmountDue,
    decimal AmountPaid,
    decimal Balance,
    string Status,
    DateTimeOffset? PaidAt,
    bool LateFeeApplied,
    string? Notes);

public sealed record PaymentPlanDto(
    Guid Id,
    Guid ContractId,
    decimal DepositPercent,
    decimal DepositAmount,
    decimal FinancedAmount,
    int InstalmentCount,
    string Frequency,
    DateOnly StartDate,
    decimal? EscalationPercent,
    int GracePeriodDays,
    string Status,
    decimal TotalScheduled,
    IReadOnlyList<InstalmentDto> Instalments,
    DateTimeOffset CreatedAt);

public sealed record ContractDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerName,
    Guid DevelopmentId,
    string DevelopmentName,
    Guid? PlotId,
    string? PlotNumber,
    Guid? QuoteId,
    Guid? ReservationId,
    string Type,
    string Status,
    DateOnly ContractDate,
    DateOnly? EffectiveDate,
    DateOnly? CompletionDate,
    string Currency,
    decimal ContractValue,
    decimal DiscountTotal,
    decimal TaxTotal,
    decimal DepositAmount,
    bool DepositPaid,
    decimal AmountPaid,
    decimal Balance,
    Guid? SalesRepId,
    string? SalesRep,
    string? Terms,
    string? SpecialConditions,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ActivatedAt,
    DateTimeOffset? SuspendedAt,
    string? SuspensionReason,
    DateTimeOffset? CancelledAt,
    string? CancellationReason,
    DateTimeOffset? CompletedAt,
    IReadOnlyList<ContractLineDto> Lines,
    PaymentPlanDto? PaymentPlan,
    DateTimeOffset CreatedAt);

public sealed record PaymentPlanPreviewRowDto(int Number, DateOnly DueDate, decimal Amount);

public sealed record PaymentPlanPreviewDto(
    Guid ContractId,
    decimal ContractValue,
    decimal DepositAmount,
    decimal DepositPercent,
    decimal FinancedAmount,
    int InstalmentCount,
    string Frequency,
    DateOnly StartDate,
    decimal? EscalationPercent,
    int GracePeriodDays,
    decimal TotalScheduled,
    IReadOnlyList<PaymentPlanPreviewRowDto> Rows);

public sealed record DepositResultDto(Guid ContractId, bool DepositPaid, decimal DepositAmount);

public sealed record SalesTargetDto(
    Guid Id,
    string Period,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string Scope,
    string ScopeName,
    Guid? ScopeReferenceId,
    decimal TargetAmount,
    int TargetUnits,
    string Currency,
    string? Notes,
    decimal AchievedAmount,
    int AchievedUnits,
    decimal AttainmentPercent);

public sealed record DiscountRequestDto(
    Guid Id,
    Guid? QuoteId,
    Guid? ContractId,
    string Type,
    decimal Value,
    string Reason,
    string Status,
    Guid? RequestedBy,
    string? RequesterName,
    DateTimeOffset RequestedAt,
    Guid? DecidedBy,
    string? DeciderName,
    DateTimeOffset? DecidedAt,
    string? DecisionNotes);

// ----- accounting ---------------------------------------------------------

public sealed record AccountingChartPointDto(string Label, decimal Value);

public sealed record RecentJournalDto(
    Guid Id,
    string Number,
    DateOnly Date,
    string Description,
    decimal Amount,
    string Status,
    string Source);

public sealed record AccountingDashboardDto(
    decimal Receivables,
    decimal Overdue,
    decimal CashThisMonth,
    decimal InvoicedThisMonth,
    decimal RevenueThisMonth,
    int OpenInvoices,
    int OverdueInvoices,
    int DraftJournals,
    IReadOnlyList<AccountingChartPointDto> RevenueByMonth,
    IReadOnlyList<AccountingChartPointDto> ReceivablesAging,
    IReadOnlyList<RecentJournalDto> RecentJournals);

public sealed record AccountingCustomerOptionDto(
    Guid Id,
    string Number,
    string DisplayName,
    string? Email);

public sealed record AccountDto(
    Guid Id,
    string Code,
    string Name,
    string Type,
    string? Description,
    string? ParentCode,
    bool IsPostable,
    bool IsActive,
    decimal DebitTotal,
    decimal CreditTotal,
    decimal Balance,
    int LineCount);

public sealed record AccountOptionDto(Guid Id, string Code, string Name, string Type);

public sealed record TrialBalanceRowDto(
    string Code,
    string Name,
    string Type,
    decimal Debit,
    decimal Credit,
    decimal Balance);

public sealed record TrialBalanceDto(
    DateOnly? From,
    DateOnly? To,
    IReadOnlyList<TrialBalanceRowDto> Rows,
    decimal TotalDebit,
    decimal TotalCredit);

public sealed record JournalLineDto(
    Guid Id,
    Guid AccountId,
    string AccountCode,
    string AccountName,
    string? Description,
    decimal Debit,
    decimal Credit);

public sealed record JournalListItemDto(
    Guid Id,
    string Number,
    DateOnly Date,
    string Description,
    string? Reference,
    string Source,
    string Status,
    string Currency,
    decimal TotalDebit,
    decimal TotalCredit,
    int LineCount,
    DateTimeOffset? PostedAt,
    DateTimeOffset? CreatedAt);

public sealed record JournalDto(
    Guid Id,
    string Number,
    DateOnly Date,
    string Description,
    string? Reference,
    string Source,
    string Status,
    string Currency,
    decimal TotalDebit,
    decimal TotalCredit,
    DateTimeOffset? PostedAt,
    DateTimeOffset? CreatedAt,
    IReadOnlyList<JournalLineDto> Lines);

public sealed record InvoiceLineDto(
    Guid Id,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal TaxAmount,
    decimal LineTotal);

public sealed record InvoiceListItemDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerName,
    string CustomerNumber,
    DateOnly Date,
    DateOnly DueDate,
    string Currency,
    decimal Total,
    decimal AmountPaid,
    decimal Balance,
    string Status,
    DateTimeOffset? IssuedAt);

public sealed record ReceiptDto(
    Guid Id,
    string Number,
    Guid InvoiceId,
    string InvoiceNumber,
    Guid CustomerId,
    string CustomerName,
    DateOnly Date,
    decimal Amount,
    string Method,
    string? Reference,
    string? Notes,
    DateTimeOffset? CreatedAt);

public sealed record InvoiceDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerName,
    string CustomerNumber,
    DateOnly Date,
    DateOnly DueDate,
    string Currency,
    string Status,
    decimal SubTotal,
    decimal TaxTotal,
    decimal Total,
    decimal AmountPaid,
    decimal Balance,
    string? Notes,
    Guid? JournalEntryId,
    DateTimeOffset? IssuedAt,
    DateTimeOffset? VoidedAt,
    string? VoidReason,
    IReadOnlyList<InvoiceLineDto> Lines,
    IReadOnlyList<ReceiptDto> Receipts,
    DateTimeOffset? CreatedAt);

// ----- procurement --------------------------------------------------------

public sealed record ProcurementChartPointDto(string Label, decimal Value);

public sealed record VendorSpendDto(
    Guid VendorId,
    string VendorName,
    decimal Spend,
    int Orders);

public sealed record RecentPurchaseOrderDto(
    Guid Id,
    string Number,
    string VendorName,
    decimal Total,
    string Status,
    DateOnly Date,
    DateOnly ExpectedDate);

public sealed record ProcurementDashboardDto(
    decimal CommittedSpend,
    decimal ReceivedValue,
    decimal ThisMonthSpend,
    int OpenOrders,
    int PendingReceipts,
    int ActiveVendors,
    IReadOnlyList<ProcurementChartPointDto> SpendByMonth,
    IReadOnlyList<ProcurementChartPointDto> SpendByCategory,
    IReadOnlyList<VendorSpendDto> TopVendors,
    IReadOnlyList<RecentPurchaseOrderDto> RecentOrders);

public sealed record VendorDto(
    Guid Id,
    string Number,
    string Name,
    string Category,
    string Status,
    string? Email,
    string? Phone,
    string? ContactName,
    string? TaxId,
    string? Address,
    string? Notes,
    int OrderCount,
    decimal CommittedSpend,
    DateTimeOffset? CreatedAt);

public sealed record VendorListItemDto(
    Guid Id,
    string Number,
    string Name,
    string Category,
    string Status,
    string? Email,
    string? Phone,
    int OrderCount,
    decimal CommittedSpend);

public sealed record VendorOptionDto(Guid Id, string Number, string Name, string Status);

public sealed record PurchaseOrderLineDto(
    Guid Id,
    string Description,
    string Category,
    decimal Quantity,
    decimal UnitPrice,
    decimal TaxAmount,
    decimal LineTotal,
    decimal QuantityReceived,
    decimal Remaining);

public sealed record GoodsReceiptSummaryDto(
    Guid Id,
    string Number,
    DateOnly Date,
    string? ReceivedBy,
    decimal TotalQuantity);

public sealed record PurchaseOrderListItemDto(
    Guid Id,
    string Number,
    Guid VendorId,
    string VendorName,
    DateOnly Date,
    DateOnly ExpectedDate,
    string Currency,
    decimal Total,
    string Status,
    DateTimeOffset? IssuedAt);

public sealed record PurchaseOrderDto(
    Guid Id,
    string Number,
    Guid VendorId,
    string VendorName,
    string VendorNumber,
    DateOnly Date,
    DateOnly ExpectedDate,
    string Currency,
    string Status,
    decimal SubTotal,
    decimal TaxTotal,
    decimal Total,
    string? Notes,
    DateTimeOffset? IssuedAt,
    DateTimeOffset? CancelledAt,
    string? CancelReason,
    IReadOnlyList<PurchaseOrderLineDto> Lines,
    IReadOnlyList<GoodsReceiptSummaryDto> Receipts,
    DateTimeOffset? CreatedAt);

public sealed record GoodsReceiptLineDto(
    Guid Id,
    Guid PurchaseOrderLineId,
    string Description,
    decimal Quantity);

public sealed record GoodsReceiptListItemDto(
    Guid Id,
    string Number,
    Guid PurchaseOrderId,
    string OrderNumber,
    Guid VendorId,
    string VendorName,
    DateOnly Date,
    string? ReceivedBy,
    decimal TotalQuantity);

public sealed record GoodsReceiptDto(
    Guid Id,
    string Number,
    Guid PurchaseOrderId,
    string OrderNumber,
    Guid VendorId,
    string VendorName,
    DateOnly Date,
    string? ReceivedBy,
    string? Notes,
    decimal TotalQuantity,
    IReadOnlyList<GoodsReceiptLineDto> Lines,
    DateTimeOffset? CreatedAt);

// ----- inventory ----------------------------------------------------------

public sealed record InventoryChartPointDto(string Label, decimal Value);

public sealed record LowStockItemDto(
    Guid Id,
    string Code,
    string Name,
    string Unit,
    decimal OnHand,
    decimal ReorderLevel);

public sealed record RecentMovementDto(
    Guid Id,
    string Number,
    string ItemName,
    string StoreName,
    string Type,
    string Direction,
    decimal Quantity,
    DateOnly Date);

public sealed record InventoryDashboardDto(
    decimal TotalStockValue,
    int TotalItems,
    int LowStockCount,
    int MovementsThisMonth,
    int ActiveStores,
    IReadOnlyList<InventoryChartPointDto> StockValueByCategory,
    IReadOnlyList<InventoryChartPointDto> MovementsByMonth,
    IReadOnlyList<LowStockItemDto> LowStockItems,
    IReadOnlyList<RecentMovementDto> RecentMovements);

public sealed record StoreDto(
    Guid Id,
    string Number,
    string Name,
    string Kind,
    string Status,
    string? Location,
    string? Notes,
    int ItemCount,
    decimal OnHand,
    decimal StockValue,
    DateTimeOffset? CreatedAt);

public sealed record StoreListItemDto(
    Guid Id,
    string Number,
    string Name,
    string Kind,
    string Status,
    string? Location,
    int ItemCount,
    decimal OnHand,
    decimal StockValue);

public sealed record StoreOptionDto(Guid Id, string Number, string Name, string Status);

public sealed record ItemStoreBalanceDto(Guid StoreId, string StoreName, decimal OnHand);

public sealed record ItemDto(
    Guid Id,
    string Code,
    string Name,
    string Category,
    string Unit,
    decimal ReorderLevel,
    decimal UnitCost,
    string Status,
    string? Notes,
    decimal OnHand,
    decimal StockValue,
    bool IsLow,
    IReadOnlyList<ItemStoreBalanceDto> StoreBalances,
    DateTimeOffset? CreatedAt);

public sealed record ItemListItemDto(
    Guid Id,
    string Code,
    string Name,
    string Category,
    string Unit,
    decimal UnitCost,
    decimal ReorderLevel,
    string Status,
    decimal OnHand,
    decimal StockValue,
    bool IsLow);

public sealed record ItemOptionDto(Guid Id, string Code, string Name, string Unit, decimal UnitCost, string Status);

public sealed record MovementListItemDto(
    Guid Id,
    string Number,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    Guid StoreId,
    string StoreName,
    string Type,
    string Direction,
    decimal Quantity,
    string Unit,
    DateOnly Date,
    string? Reference);

public sealed record MovementDto(
    Guid Id,
    string Number,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    Guid StoreId,
    string StoreName,
    string Type,
    string Direction,
    decimal Quantity,
    string Unit,
    DateOnly Date,
    string? Reference,
    string? Notes,
    DateTimeOffset? CreatedAt);

public sealed record TransferLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string Unit,
    decimal Quantity);

public sealed record TransferListItemDto(
    Guid Id,
    string Number,
    Guid FromStoreId,
    string FromStoreName,
    Guid ToStoreId,
    string ToStoreName,
    DateOnly Date,
    string Status,
    decimal TotalQuantity);

public sealed record TransferDto(
    Guid Id,
    string Number,
    Guid FromStoreId,
    string FromStoreName,
    Guid ToStoreId,
    string ToStoreName,
    DateOnly Date,
    string Status,
    string? Notes,
    decimal TotalQuantity,
    IReadOnlyList<TransferLineDto> Lines,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CreatedAt);

public sealed record CountLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string Unit,
    decimal SystemQuantity,
    decimal CountedQuantity,
    decimal Variance);

public sealed record CountListItemDto(
    Guid Id,
    string Number,
    Guid StoreId,
    string StoreName,
    DateOnly Date,
    string Status,
    int LineCount,
    decimal Variance);

public sealed record CountDto(
    Guid Id,
    string Number,
    Guid StoreId,
    string StoreName,
    DateOnly Date,
    string Status,
    string? Notes,
    decimal Variance,
    IReadOnlyList<CountLineDto> Lines,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CreatedAt);

// ----- investment ---------------------------------------------------------

public sealed record InvestmentChartPointDto(string Label, decimal Value);

public sealed record RecentCallDto(
    Guid Id,
    string Number,
    string InvestmentName,
    DateOnly Date,
    decimal Amount,
    string Status);

public sealed record RecentDistributionDto(
    Guid Id,
    string Number,
    string InvestmentName,
    DateOnly Date,
    decimal Amount,
    string Type,
    string Status);

public sealed record InvestmentDashboardDto(
    decimal TotalCommitted,
    decimal CapitalCalled,
    decimal DistributionsPaid,
    int ActiveInvestors,
    int OpenInvestments,
    IReadOnlyList<InvestmentChartPointDto> CommitmentsByInvestment,
    IReadOnlyList<InvestmentChartPointDto> CallsByMonth,
    IReadOnlyList<RecentCallDto> RecentCalls,
    IReadOnlyList<RecentDistributionDto> RecentDistributions);

public sealed record InvestorDto(
    Guid Id,
    string Number,
    string Name,
    string Type,
    string Status,
    string? Email,
    string? Phone,
    string? Country,
    string? Notes,
    int CommitmentCount,
    decimal CommittedCapital,
    DateTimeOffset? CreatedAt);

public sealed record InvestorListItemDto(
    Guid Id,
    string Number,
    string Name,
    string Type,
    string Status,
    string? Email,
    string? Country,
    int CommitmentCount,
    decimal CommittedCapital);

public sealed record InvestorOptionDto(Guid Id, string Number, string Name, string Status);

public sealed record InvestmentDto(
    Guid Id,
    string Number,
    string Name,
    string AssetClass,
    decimal TargetAmount,
    string Currency,
    string Status,
    DateOnly? OpenDate,
    DateOnly? CloseDate,
    string? Notes,
    decimal CommittedCapital,
    decimal RemainingTarget,
    int CommitmentCount,
    decimal CalledCapital,
    decimal DistributedCapital,
    DateTimeOffset? CreatedAt);

public sealed record InvestmentListItemDto(
    Guid Id,
    string Number,
    string Name,
    string AssetClass,
    decimal TargetAmount,
    decimal CommittedCapital,
    decimal RemainingTarget,
    string Currency,
    string Status,
    int CommitmentCount);

public sealed record InvestmentOptionDto(
    Guid Id,
    string Number,
    string Name,
    string Status,
    decimal TargetAmount,
    decimal CommittedCapital);

public sealed record CommitmentDto(
    Guid Id,
    string Number,
    Guid InvestorId,
    string InvestorNumber,
    string InvestorName,
    Guid InvestmentId,
    string InvestmentNumber,
    string InvestmentName,
    decimal Amount,
    DateOnly CommittedOn,
    string Status,
    string? Notes,
    decimal CalledAmount,
    decimal DistributedAmount,
    DateTimeOffset? CreatedAt);

public sealed record CommitmentListItemDto(
    Guid Id,
    string Number,
    string InvestorName,
    string InvestmentName,
    decimal Amount,
    DateOnly CommittedOn,
    string Status);

public sealed record CallLineDto(
    Guid Id,
    Guid CommitmentId,
    string CommitmentNumber,
    string InvestorName,
    decimal Amount);

public sealed record CallListItemDto(
    Guid Id,
    string Number,
    string InvestmentName,
    DateOnly Date,
    DateOnly DueDate,
    decimal Amount,
    string Status,
    int LineCount);

public sealed record CallDto(
    Guid Id,
    string Number,
    Guid InvestmentId,
    string InvestmentNumber,
    string InvestmentName,
    string Currency,
    DateOnly Date,
    DateOnly DueDate,
    decimal Amount,
    string? Purpose,
    string Status,
    string? Notes,
    IReadOnlyList<CallLineDto> Lines,
    DateTimeOffset? IssuedAt,
    DateTimeOffset? SettledAt,
    DateTimeOffset? CreatedAt);

public sealed record DistributionLineDto(
    Guid Id,
    Guid CommitmentId,
    string CommitmentNumber,
    string InvestorName,
    decimal Amount);

public sealed record DistributionListItemDto(
    Guid Id,
    string Number,
    string InvestmentName,
    DateOnly Date,
    decimal Amount,
    string Type,
    string Status,
    int LineCount);

public sealed record DistributionDto(
    Guid Id,
    string Number,
    Guid InvestmentId,
    string InvestmentNumber,
    string InvestmentName,
    string Currency,
    DateOnly Date,
    decimal Amount,
    string Type,
    string Status,
    string? Notes,
    IReadOnlyList<DistributionLineDto> Lines,
    DateTimeOffset? ApprovedAt,
    DateTimeOffset? PaidAt,
    DateTimeOffset? CreatedAt);
