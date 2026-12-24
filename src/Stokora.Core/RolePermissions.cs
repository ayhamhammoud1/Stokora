using Stokora.Core.Contracts;

namespace Stokora.Core;

public static class RolePermissions
{
    // Explicit bit positions are persisted. Never reorder them with UI controls.
    public const int All = (1 << 14) - 1;

    public static int DefaultMask(EmployeeRole role) => role switch
    {
        EmployeeRole.Owner => All,
        EmployeeRole.Manager => (1 << 11) - 1,
        EmployeeRole.Cashier => 1 << 5,
        EmployeeRole.InventoryClerk => 1 << 4,
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };

    public static int ToMask(PermissionSet permissions)
    {
        bool[] flags = [permissions.CanViewCostAndProfit, permissions.CanViewFinancialReports,
            permissions.CanExportReports, permissions.CanManageCatalogAndPrices, permissions.CanManageInventory,
            permissions.CanSellPos, permissions.CanApplyDiscounts, permissions.CanProcessReturns,
            permissions.CanManagePurchasesAndSuppliers, permissions.CanManagePayments, permissions.CanManageExpenses,
            permissions.CanManageEmployees, permissions.CanManageStoreSettings, permissions.CanBackupAndRestore];
        int mask = 0;
        for (int i = 0; i < flags.Length; i++)
            if (flags[i]) mask |= 1 << i;
        return mask;
    }

    public static PermissionSet Read(int mask)
    {
        if ((mask & ~All) != 0) throw new ArgumentOutOfRangeException(nameof(mask));
        bool Has(int bit) => (mask & (1 << bit)) != 0;
        return new(CanViewCostAndProfit: Has(0), CanViewFinancialReports: Has(1),
            CanExportReports: Has(2), CanManageCatalogAndPrices: Has(3), CanManageInventory: Has(4),
            CanSellPos: Has(5), CanApplyDiscounts: Has(6), CanProcessReturns: Has(7),
            CanManagePurchasesAndSuppliers: Has(8), CanManagePayments: Has(9), CanManageExpenses: Has(10),
            CanManageEmployees: Has(11), CanManageStoreSettings: Has(12), CanBackupAndRestore: Has(13));
    }
}
