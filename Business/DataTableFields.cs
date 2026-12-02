using Core.Dtos.DataTable;
using Core.Enums;
using Microsoft.AspNetCore.Identity;
using System.Reflection;

namespace Business
{
    // A grid's sorts and filters name their fields in the request, and the helpers in
    // ExtentionMethods follow a dotted name through related rows. So a filter could reach a
    // column that no grid shows, and the row count gave it away. A grid now sorts and
    // filters only by a value column of the row itself.
    public static class DataTableFields
    {
        // The columns that stand for a password and a sign-in: never sorted or filtered by,
        // on whatever grid they turn up.
        private static readonly HashSet<string> Secret = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            nameof(IdentityUser<Guid>.PasswordHash),
            nameof(IdentityUser<Guid>.SecurityStamp),
        };

        public static bool IsAllowed<TEntity>(string? fieldName)
        {
            if (string.IsNullOrEmpty(fieldName) || !fieldName.All(x => char.IsLetterOrDigit(x) || x == '_') || Secret.Contains(fieldName))
                return false;

            return typeof(TEntity).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Any(x => string.Equals(x.Name, fieldName, StringComparison.OrdinalIgnoreCase) && IsValue(x.PropertyType));
        }

        // Whether a grid puts the filter on its query at all. These are the tests GetDataTable
        // makes before it does, so change the two together. A box that was cleared comes along
        // empty and is passed over, whatever it is called.
        public static bool IsApplied(DataTableFilterDto filter)
        {
            return filter.FilterType switch
            {
                DataTableFiltersEnum.contains => !string.IsNullOrEmpty(filter.Value),
                DataTableFiltersEnum.equals or DataTableFiltersEnum.notEquals => filter.Value != null,
                DataTableFiltersEnum.@in => filter.Values?.Count > 0,
                DataTableFiltersEnum.between => filter.Values?.Count == 2,
                _ => false,
            };
        }

        // A value with a column of its own, not a related row or a list of them.
        private static bool IsValue(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;

            return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal)
                || type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(TimeSpan)
                || type == typeof(Guid) || type == typeof(DateOnly) || type == typeof(TimeOnly);
        }
    }
}
