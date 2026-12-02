using Core.Dtos.DataTable;
using Core.Enums;
using Core.Models;

namespace Business.Tests
{
    /// <summary>
    /// What a grid may be sorted and filtered by, as the request names it: a value column of the
    /// row itself. Never another row's, and never what stands for a password.
    /// </summary>
    public sealed class DataTableFieldsTests
    {
        private enum Colour { Red }

        private sealed class Parent
        {
            public string Name { get; set; } = "";
        }

        private sealed class Row
        {
            public int Id { get; set; }
            public int? Number { get; set; }
            public string Name { get; set; } = "";
            public decimal Price { get; set; }
            public bool IsPrimary { get; set; }
            public DateTime On { get; set; }
            public DateTime? DecidedOn { get; set; }
            public Guid UserId { get; set; }
            public Colour Colour { get; set; }
            public TimeSpan Length { get; set; }
            public string CreatedBy_FullName { get; set; } = "";
            public Parent Parent { get; set; } = new Parent();
            public List<Parent> Parents { get; set; } = new List<Parent>();
            public byte[] Image { get; set; } = [];
            public string PasswordHash { get; set; } = "";
            public string SecurityStamp { get; set; } = "";
            internal string Hidden { get; set; } = "";
            public static string Shared { get; set; } = "";
            public string Field = "";
        }

        [Theory]
        [InlineData("Id")]
        [InlineData("Number")]
        [InlineData("Name")]
        [InlineData("Price")]
        [InlineData("IsPrimary")]
        [InlineData("On")]
        [InlineData("DecidedOn")]
        [InlineData("UserId")]
        [InlineData("Colour")]
        [InlineData("Length")]
        [InlineData("CreatedBy_FullName")]
        // In any case, as the helpers find it.
        [InlineData("id")]
        [InlineData("NAME")]
        [InlineData("isprimary")]
        public void A_value_column_of_the_row_is_allowed(string field)
        {
            DataTableFields.IsAllowed<Row>(field).ShouldBeTrue();
        }

        [Theory]
        // Another row, or a list of them, and anything reached through one.
        [InlineData("Parent.Name")]
        [InlineData("parent.name")]
        [InlineData("Parent")]
        [InlineData("Parents")]
        [InlineData("Name.Length")]
        // Not a column, or not one of its own.
        [InlineData("Missing")]
        [InlineData("Image")]
        [InlineData("Hidden")]
        [InlineData("Shared")]
        [InlineData("Field")]
        // Not a name at all.
        [InlineData("")]
        [InlineData(null)]
        [InlineData(" Name")]
        [InlineData("Name ")]
        [InlineData("Na-me")]
        [InlineData("Name()")]
        // What stands for a password and a sign-in, whatever the grid.
        [InlineData("PasswordHash")]
        [InlineData("passwordhash")]
        [InlineData("SecurityStamp")]
        public void Anything_else_is_refused(string? field)
        {
            DataTableFields.IsAllowed<Row>(field).ShouldBeFalse();
        }

        // The members' grid.
        [Theory]
        [InlineData("firstName", true)]
        [InlineData("email", true)]
        [InlineData("createdOn", true)]
        [InlineData("userStatusId", true)]
        [InlineData("medicalHistory", true)]
        [InlineData("passwordHash", false)]
        [InlineData("securityStamp", false)]
        [InlineData("profileImage", false)]
        [InlineData("userStatus", false)]
        [InlineData("userStatus.name", false)]
        [InlineData("subscriptions", false)]
        public void Of_a_member(string field, bool expected)
        {
            DataTableFields.IsAllowed<User>(field).ShouldBe(expected);
        }


        // ================================================================
        // Which filters are put on the query at all
        // ================================================================

        [Theory]
        [InlineData(DataTableFiltersEnum.contains, "x", true)]
        // A box that was cleared.
        [InlineData(DataTableFiltersEnum.contains, "", false)]
        [InlineData(DataTableFiltersEnum.contains, null, false)]
        // Empty is a value to these; the word null is too.
        [InlineData(DataTableFiltersEnum.equals, "", true)]
        [InlineData(DataTableFiltersEnum.equals, "null", true)]
        [InlineData(DataTableFiltersEnum.equals, null, false)]
        [InlineData(DataTableFiltersEnum.notEquals, "", true)]
        [InlineData(DataTableFiltersEnum.notEquals, null, false)]
        // The kinds the grid does not know.
        [InlineData(DataTableFiltersEnum.custom, "x", false)]
        [InlineData(DataTableFiltersEnum.startsWith, "x", false)]
        [InlineData(DataTableFiltersEnum.@in, "x", false)]
        [InlineData(DataTableFiltersEnum.between, "x", false)]
        public void A_filter_of_one_value_is_applied(DataTableFiltersEnum type, string? value, bool expected)
        {
            DataTableFields.IsApplied(new DataTableFilterDto { FieldName = "Name", FilterType = type, Value = value }).ShouldBe(expected);
        }

        [Theory]
        [InlineData(DataTableFiltersEnum.@in, 0, false)]
        [InlineData(DataTableFiltersEnum.@in, 1, true)]
        [InlineData(DataTableFiltersEnum.@in, 3, true)]
        // It takes two edges.
        [InlineData(DataTableFiltersEnum.between, 1, false)]
        [InlineData(DataTableFiltersEnum.between, 2, true)]
        [InlineData(DataTableFiltersEnum.between, 3, false)]
        [InlineData(DataTableFiltersEnum.custom, 2, false)]
        [InlineData(DataTableFiltersEnum.contains, 2, false)]
        [InlineData(DataTableFiltersEnum.equals, 2, false)]
        public void A_filter_of_values_is_applied(DataTableFiltersEnum type, int count, bool expected)
        {
            List<string> values = Enumerable.Range(1, count).Select(x => "2031-03-0" + x).ToList();

            DataTableFields.IsApplied(new DataTableFilterDto { FieldName = "On", FilterType = type, Values = values }).ShouldBe(expected);
        }

        // Json that says null is refused before a grid sees it; a controller called by hand can
        // still be handed one.
        [Theory]
        [InlineData(DataTableFiltersEnum.@in)]
        [InlineData(DataTableFiltersEnum.between)]
        public void No_list_at_all_is_not_applied(DataTableFiltersEnum type)
        {
            DataTableFields.IsApplied(new DataTableFilterDto { FieldName = "On", FilterType = type, Values = null! }).ShouldBeFalse();
        }
    }
}
