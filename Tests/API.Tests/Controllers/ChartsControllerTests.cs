using API.Tests.Host;
using Core.Dtos.Chart;
using Core.Dtos.Subscription;
using Core.Enums;
using Core.Models;
using Tests.Shared;

namespace API.Tests.Controllers
{
    /// <summary>
    /// The numbers on the administrator's home page.
    /// </summary>
    public sealed class ChartsControllerTests : ApiTest
    {
        private static readonly TimeZoneInfo Athens = TimeZoneInfo.FindSystemTimeZoneById("Europe/Athens");

        // A Wednesday in winter, by the gym's clock. Summer time starts on 30 March 2031.
        private static readonly DateTime GymToday = new DateTime(2031, 3, 12);

        private readonly DateTime _today = Midnight.Today();
        private readonly User _user;

        public ChartsControllerTests(ApiFixture api) : base(api)
        {
            _user = Seed.User(x => x.CreatedOn = new DateTime(2031, 3, 5));
        }

        private async Task<ChartDataDto> ChartsAsync(params string[] permissions)
        {
            ApiResult<ChartDataDto> result = await GetAsync<ChartDataDto>(Caller.Of(_user, permissions), "api/Charts");

            result.ShouldSucceed();

            return result.Value;
        }

        private async Task<SubscriptionChartsDto> SubscriptionsAsync()
        {
            return (await ChartsAsync("SubscriptionsAdmin_View")).Subscriptions.ShouldNotBeNull();
        }

        private async Task<AttendanceChartsDto> AttendancesAsync()
        {
            return (await ChartsAsync("TrainGroups_View")).Attendances.ShouldNotBeNull();
        }

        // The moment, kept in UTC as the app keeps it, at which the gym's clock reads this.
        private static DateTime OnGymClock(DateTime wall)
        {
            return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(wall, DateTimeKind.Unspecified), Athens);
        }

        private void Approve(int amount, DateTime? gymTime, SubscriptionStatusEnum status = SubscriptionStatusEnum.APPROVED)
        {
            Seed.Subscription(_user, amount, status, x => x.DecidedOn = gymTime == null ? null : OnGymClock(gymTime.Value));
        }

        // An attendance as the app writes one: the day at midnight, and the session copied down.
        private TrainGroupΑttendance Attended(DateTime day, TrainGroup group, User? member = null)
        {
            return Seed.Attendance(member ?? Seed.User(), day, group, x =>
            {
                x.TrainGroupTitle = group.Title;
                x.TrainGroupStartOn = group.StartOn;
                x.TrainGroupDuration = group.Duration;
            });
        }

        private TrainGroup GroupAt(int hour, int minute = 0, string? title = null, User? trainer = null)
        {
            return Seed.Group(trainer ?? _user, x =>
            {
                x.StartOn = new DateTime(2025, 1, 1, hour, minute, 0);
                if (title != null)
                    x.Title = title;
            });
        }


        // ================================================================
        // Mails
        // ================================================================

        // Seven days ending with today, each with what was written on it, whatever its state.
        [Fact]
        public async Task The_mails_of_the_last_seven_days_are_counted_by_day()
        {
            foreach (int daysAgo in new[] { 0, 0, 1, 6, 6, 6, 7, 30 })
                Seed.Mail(_user, x => x.CreatedOn = _today.AddDays(-daysAgo).AddMinutes(1));
            Seed.Mail(_user, x => { x.CreatedOn = _today.AddDays(-3).AddHours(23); x.Status = MailStatusEnum.FAILED; });

            List<DailyEmailCountDto> days = (await ChartsAsync()).DailyEmails;

            days.Select(x => x.Date).ShouldBe(Enumerable.Range(0, 7).Select(x => _today.AddDays(x - 6)));
            days.Select(x => x.Count).ShouldBe([3, 0, 0, 1, 0, 1, 2]);
        }

        [Fact]
        public async Task A_gym_that_sent_nothing_has_seven_empty_days()
        {
            (await ChartsAsync()).DailyEmails.Select(x => x.Count).ShouldBe([0, 0, 0, 0, 0, 0, 0]);
        }

        // Google allows five hundred a day; what went in the last twenty-four hours is taken off.
        [Theory]
        [InlineData(0, 500)]
        [InlineData(1, 499)]
        [InlineData(499, 1)]
        [InlineData(500, 0)]
        [InlineData(501, 0)]
        public async Task What_is_left_of_the_days_mails_is_never_less_than_none(int sent, int left)
        {
            Database.Change(db => db.Mails.AddRange(Enumerable.Range(0, sent).Select(x => new Mail { UserId = _user.Id, CreatedOn = DateTime.UtcNow.AddHours(-1) })));

            (await ChartsAsync()).AvailableEmails.ShouldBe(left);
        }

        [Fact]
        public async Task A_mail_from_before_the_last_twenty_four_hours_no_longer_counts()
        {
            Seed.Mail(_user, x => x.CreatedOn = DateTime.UtcNow.AddHours(-24).AddMinutes(1));
            Seed.Mail(_user, x => x.CreatedOn = DateTime.UtcNow.AddHours(-24).AddMinutes(-1));

            (await ChartsAsync()).AvailableEmails.ShouldBe(499);
        }


        // ================================================================
        // Members
        // ================================================================

        [Fact]
        public async Task The_members_are_added_up_month_by_month()
        {
            foreach (string joined in new[] { "2031-05-31", "2031-03-31", "2031-05-01", "2030-03-10", "2032-01-01" })
                Seed.User(x => x.CreatedOn = DateTime.Parse(joined));

            List<UserGrowthDto> months = (await ChartsAsync()).UserGrowth;

            // A month nobody joined in is not there; the same month of another year is another.
            months.Select(x => $"{x.Date:yyyy-MM-dd} {x.Cumulative}").ShouldBe(["2030-03-01 1", "2031-03-01 3", "2031-05-01 5", "2032-01-01 6"]);
        }


        // ================================================================
        // Subscriptions
        // ================================================================

        [Fact]
        public async Task Somebody_without_the_permission_gets_everything_but_the_subscriptions()
        {
            (await ChartsAsync()).Subscriptions.ShouldBeNull();
            (await ChartsAsync("Subscriptions_View", "SubscriptionsAdmin_Edit")).Subscriptions.ShouldBeNull();
        }

        // Twelve months ending with this one, empty ones and all, by the gym's calendar: the
        // first minutes of a month at the gym are still the month before in UTC.
        [Fact]
        public async Task The_lessons_approved_are_added_up_for_twelve_months()
        {
            AtTheGym(GymToday.AddHours(10));
            DateTime month = new DateTime(2031, 3, 1);

            Approve(1, month);
            Approve(2, month.AddDays(5));
            Approve(4, month.AddMonths(1).AddTicks(-1));
            Approve(8, month.AddTicks(-1));
            Approve(16, month.AddMonths(-11));
            Approve(-3, month.AddMonths(-5));
            // Too old, too new, never decided, or not approved.
            Approve(100, month.AddMonths(-11).AddTicks(-1));
            Approve(100, month.AddMonths(1));
            Approve(100, null);
            Approve(100, month, SubscriptionStatusEnum.REJECTED);
            Approve(100, month, SubscriptionStatusEnum.PENDING);

            List<SubscriptionMonthDto> months = (await SubscriptionsAsync()).MonthlyApproved;

            months.Select(x => new DateTime(x.Year, x.Month, 1)).ShouldBe(Enumerable.Range(-11, 12).Select(x => month.AddMonths(x)));
            months.Select(x => x.Amount).ShouldBe([16, 0, 0, 0, 0, 0, -3, 0, 0, 0, 8, 7]);
        }

        // Twelve weeks ending with this one, each from Monday to Sunday by the gym's clock.
        [Fact]
        public async Task The_lessons_approved_are_added_up_for_twelve_weeks_from_monday()
        {
            AtTheGym(GymToday.AddHours(10));
            DateTime monday = new DateTime(2031, 3, 10);

            Approve(1, monday);
            Approve(2, monday.AddDays(7).AddTicks(-1));
            Approve(4, monday.AddTicks(-1));
            Approve(8, monday.AddDays(-77));
            Approve(-16, monday.AddDays(-35).AddHours(12));
            // Too old, too new, never decided, or not approved.
            Approve(100, monday.AddDays(-77).AddTicks(-1));
            Approve(100, monday.AddDays(7));
            Approve(100, null);
            Approve(100, monday, SubscriptionStatusEnum.REJECTED);
            Approve(100, monday, SubscriptionStatusEnum.PENDING);

            List<SubscriptionWeekDto> weeks = (await SubscriptionsAsync()).WeeklyApproved;

            weeks.Select(x => new DateTime(x.Year, x.Month, x.Day)).ShouldBe(Enumerable.Range(-11, 12).Select(x => monday.AddDays(7 * x)));
            weeks.Select(x => x.Amount).ShouldBe([8, 0, 0, 0, 0, 0, -16, 0, 0, 0, 4, 3]);
        }

        // On a Monday the week is that one; on a Sunday it is the one that started six days before.
        [Theory]
        [InlineData("2031-03-10 00:00", "2031-03-10")]
        [InlineData("2031-03-16 23:59", "2031-03-10")]
        [InlineData("2031-03-17 00:00", "2031-03-17")]
        public async Task The_last_week_is_the_one_today_is_in(string now, string lastMonday)
        {
            AtTheGym(DateTime.Parse(now));

            SubscriptionWeekDto week = (await SubscriptionsAsync()).WeeklyApproved.Last();

            new DateTime(week.Year, week.Month, week.Day).ShouldBe(DateTime.Parse(lastMonday));
        }

        // From the first year anything was approved in, to this one.
        [Fact]
        public async Task The_lessons_approved_are_added_up_by_year_from_the_first()
        {
            AtTheGym(GymToday.AddHours(10));

            Approve(1, new DateTime(2029, 1, 1));
            Approve(2, new DateTime(2029, 12, 31, 23, 59, 0));
            Approve(4, new DateTime(2031, 2, 1));
            Approve(8, new DateTime(2031, 12, 31));
            // Next year, never decided, or not approved: none of them starts the years earlier.
            Approve(100, new DateTime(2032, 1, 1));
            Approve(100, null);
            Approve(100, new DateTime(2020, 5, 5), SubscriptionStatusEnum.REJECTED);
            Approve(100, new DateTime(2020, 5, 5), SubscriptionStatusEnum.PENDING);

            List<SubscriptionYearDto> years = (await SubscriptionsAsync()).YearlyApproved;

            years.Select(x => $"{x.Year} {x.Amount}").ShouldBe(["2029 3", "2030 0", "2031 12"]);
        }

        [Fact]
        public async Task The_years_go_back_ten_at_most()
        {
            AtTheGym(GymToday.AddHours(10));

            Approve(16, new DateTime(2015, 6, 1));
            Approve(32, new DateTime(2021, 12, 31, 23, 59, 0));
            Approve(1, new DateTime(2022, 1, 1));

            List<SubscriptionYearDto> years = (await SubscriptionsAsync()).YearlyApproved;

            years.Select(x => x.Year).ShouldBe(Enumerable.Range(2022, 10));
            years.Select(x => x.Amount).ShouldBe([1, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
        }

        // A grant dated after this year - approved while a clock was wrong - does not start
        // the years after this one, which would leave the chart with none at all.
        [Fact]
        public async Task A_grant_dated_after_this_year_leaves_this_year_on_its_own()
        {
            AtTheGym(GymToday.AddHours(10));

            Approve(5, new DateTime(2032, 3, 1));

            List<SubscriptionYearDto> years = (await SubscriptionsAsync()).YearlyApproved;

            years.Select(x => $"{x.Year} {x.Amount}").ShouldBe(["2031 0"]);
        }

        [Fact]
        public async Task A_gym_with_no_subscriptions_has_empty_panels()
        {
            AtTheGym(GymToday.AddHours(10));

            SubscriptionChartsDto charts = await SubscriptionsAsync();

            charts.WeeklyApproved.Select(x => x.Amount).ShouldBe(Enumerable.Repeat(0, 12));
            charts.MonthlyApproved.Select(x => x.Amount).ShouldBe(Enumerable.Repeat(0, 12));
            charts.YearlyApproved.Select(x => $"{x.Year} {x.Amount}").ShouldBe(["2031 0"]);
            charts.Buckets.Select(x => $"{x.Key} {x.Count}").ShouldBe(["ONE_OR_LESS 0", "TWO_TO_FIVE 0", "SIX_TO_TEN 0", "ELEVEN_PLUS 0"]);
            charts.TopDebtors.ShouldBeEmpty();
            charts.OldestPendingRequests.ShouldBeEmpty();
        }

        // A member for every balance around every edge.
        [Fact]
        public async Task The_members_are_sorted_into_four_by_what_they_have_left()
        {
            foreach (int balance in new[] { -5, 0, 1, 2, 3, 5, 6, 7, 10, 11, 12, 100 })
                Seed.Subscription(Seed.User(), balance);

            (await SubscriptionsAsync()).Buckets.Select(x => $"{x.Key} {x.Count}").ShouldBe(["ONE_OR_LESS 3", "TWO_TO_FIVE 3", "SIX_TO_TEN 3", "ELEVEN_PLUS 3"]);
        }

        [Fact]
        public async Task The_five_who_owe_most_are_listed_the_worst_first()
        {
            for (int owed = 1; owed <= 7; owed++)
            {
                int number = owed;
                Seed.Subscription(Seed.User(x => { x.FirstName = "Member"; x.LastName = number.ToString(); }), -owed);
            }
            Seed.Subscription(Seed.User(), 0);
            Seed.Subscription(Seed.User(), 5);

            (await SubscriptionsAsync()).TopDebtors.Select(x => $"{x.FullName} {x.Balance}")
                .ShouldBe(["Member 7 -7", "Member 6 -6", "Member 5 -5", "Member 4 -4", "Member 3 -3"]);
        }

        [Theory]
        [InlineData("Maria", "", "Maria")]
        [InlineData("", "Papa", "Papa")]
        [InlineData("", "", "")]
        [InlineData("Maria", "Papa", "Maria Papa")]
        public async Task A_name_has_no_spare_space(string firstName, string lastName, string expected)
        {
            User member = Seed.User(x => { x.FirstName = firstName; x.LastName = lastName; });
            Seed.Subscription(member, -1);
            Seed.Subscription(member, 0, SubscriptionStatusEnum.PENDING);

            SubscriptionChartsDto charts = await SubscriptionsAsync();

            charts.TopDebtors.Single().FullName.ShouldBe(expected);
            charts.TopDebtors.Single().UserId.ShouldBe(member.Id.ToString());
            charts.OldestPendingRequests.Single().FullName.ShouldBe(expected);
            charts.OldestPendingRequests.Single().UserId.ShouldBe(member.Id.ToString());
        }

        [Fact]
        public async Task The_five_requests_waiting_longest_are_listed_the_oldest_first()
        {
            foreach (int days in new[] { 3, 7, 1, 5, 2, 6 })
                Seed.Subscription(Seed.User(), 0, SubscriptionStatusEnum.PENDING, x => { x.RequestedAmount = days * 10; x.CreatedOn = DateTime.UtcNow.AddDays(-days).AddMinutes(-1); });
            Seed.Subscription(_user, 0, SubscriptionStatusEnum.REJECTED, x => x.CreatedOn = DateTime.UtcNow.AddDays(-100));
            Seed.Subscription(_user, 0, SubscriptionStatusEnum.APPROVED, x => x.CreatedOn = DateTime.UtcNow.AddDays(-100));

            List<SubscriptionPendingRequestDto> requests = (await SubscriptionsAsync()).OldestPendingRequests;

            requests.Select(x => $"{x.WaitingDays} {x.RequestedAmount}").ShouldBe(["7 70", "6 60", "5 50", "3 30", "2 20"]);
            requests.ShouldAllBe(x => x.Id > 0);
        }

        // Asked a moment ago, or by a clock that is ahead, it has waited no days; asked for no
        // number, it reads as none.
        [Fact]
        public async Task A_request_never_waits_less_than_no_days()
        {
            Seed.Subscription(_user, 0, SubscriptionStatusEnum.PENDING, x => { x.RequestedAmount = null; x.CreatedOn = DateTime.UtcNow.AddDays(3); });

            SubscriptionPendingRequestDto request = (await SubscriptionsAsync()).OldestPendingRequests.Single();

            request.WaitingDays.ShouldBe(0);
            request.RequestedAmount.ShouldBe(0);
        }


        // ================================================================
        // Attendances
        // ================================================================

        // The claim the attendances list asks for, and no other.
        [Fact]
        public async Task Somebody_who_may_not_read_attendances_gets_everything_but_them()
        {
            (await ChartsAsync()).Attendances.ShouldBeNull();
            (await ChartsAsync("TrainGroups_Add", "TrainGroups_Edit", "TrainGroupParticipants_View", "SubscriptionsAdmin_View")).Attendances.ShouldBeNull();
        }

        // Thirty, ninety and three hundred and sixty-five days, each ending with today.
        [Fact]
        public async Task The_attendances_are_counted_over_three_periods_ending_today()
        {
            AtTheGym(GymToday.AddHours(10));
            TrainGroup group = GroupAt(18);

            foreach (int daysAgo in new[] { 0, 29, 30, 89, 90, 364, 365, -1 })
                Attended(GymToday.AddDays(-daysAgo), group);

            (await AttendancesAsync()).Periods.Select(x => $"{x.Days} {x.Total}").ShouldBe(["30 2", "90 4", "365 6"]);
        }

        // Just after midnight at the gym it is still the evening before in UTC.
        [Fact]
        public async Task Today_is_the_day_at_the_gym()
        {
            AtTheGym(new DateTime(2031, 3, 13, 0, 30, 0));

            Attended(new DateTime(2031, 3, 13), GroupAt(9));

            AttendancePeriodDto period = (await AttendancesAsync()).Periods.First();

            period.Total.ShouldBe(1);
            period.Slots.Single().DayOfWeek.ShouldBe((int)DayOfWeek.Thursday);
        }

        // The day of the week, and the clock each session starts at, as the calendar shows them.
        [Fact]
        public async Task The_week_is_counted_by_the_day_and_the_clock_each_session_starts_at()
        {
            AtTheGym(GymToday.AddHours(10));
            TrainGroup six = GroupAt(18);
            TrainGroup halfPastSix = GroupAt(18, 30);
            TrainGroup nine = GroupAt(9);

            Attended(new DateTime(2031, 3, 10), six);
            Attended(new DateTime(2031, 3, 3), six);
            Attended(new DateTime(2031, 3, 12), six);
            Attended(new DateTime(2031, 3, 10), halfPastSix);
            Attended(new DateTime(2031, 3, 9), nine);

            List<AttendanceSlotDto> slots = (await AttendancesAsync()).Periods.First().Slots;

            // Sunday at nine, two Mondays and a Wednesday at six, a Monday at half past.
            slots.Select(x => $"{x.Hour:00}:{x.Minute:00} {x.DayOfWeek} {x.Count}").ShouldBe(["09:00 0 1", "18:00 1 2", "18:00 3 1", "18:30 1 1"]);
        }

        // Its past stays at the hour copied down on the day; the list names it as it is now.
        [Fact]
        public async Task A_renamed_and_moved_group_counts_once_under_what_it_is_now()
        {
            AtTheGym(GymToday.AddHours(10));
            User trainer = Seed.User(x => { x.FirstName = "Nikos"; x.LastName = "Trainer"; });
            TrainGroupCategory category = Seed.Category("Yoga", "#0d9488");
            TrainGroup group = Seed.Group(trainer, x => { x.Title = "Old name"; x.TrainGroupCategoryId = category.Id; });

            Attended(new DateTime(2031, 3, 10), group);
            Attended(new DateTime(2031, 3, 3), group);
            Database.Change(db =>
            {
                TrainGroup stored = db.TrainGroups.Single(x => x.Id == group.Id);
                stored.Title = "Pilates";
                stored.StartOn = new DateTime(2025, 1, 1, 19, 15, 0);
            });
            Seed.Attendance(Seed.User(), new DateTime(2031, 3, 11), group, x =>
            {
                x.TrainGroupTitle = "Pilates";
                x.TrainGroupStartOn = new DateTime(2025, 1, 1, 19, 15, 0);
            });

            AttendancePeriodDto period = (await AttendancesAsync()).Periods.First();

            AttendanceTrainGroupDto listed = period.TopTrainGroups.Single();
            $"{listed.TrainGroupId}|{listed.Title}|{listed.Hour}|{listed.Minute}|{listed.TrainerFullName}|{listed.CategoryId}|{listed.CategoryColor}|{listed.Count}"
                .ShouldBe($"{group.Id}|Pilates|19|15|Nikos Trainer|{category.Id}|#0d9488|3");
            period.Slots.Select(x => $"{x.Hour:00}:{x.Minute:00} {x.DayOfWeek} {x.Count}").ShouldBe(["18:00 1 2", "19:15 2 1"]);
        }

        [Fact]
        public async Task A_deleted_group_is_listed_by_what_was_copied_down()
        {
            AtTheGym(GymToday.AddHours(10));
            TrainGroup group = GroupAt(7, 45, "Morning");

            Attended(GymToday, group);
            Database.Change(db => db.TrainGroups.Remove(db.TrainGroups.Single(x => x.Id == group.Id)));

            AttendanceTrainGroupDto listed = (await AttendancesAsync()).Periods.First().TopTrainGroups.Single();

            $"{listed.TrainGroupId}|{listed.Title}|{listed.Hour}|{listed.Minute}|{listed.CategoryId}|{listed.Count}".ShouldBe("|Morning|7|45||1");
        }

        // Written in by hand: by title, clock and trainer as written. One with no time is
        // counted and listed, but has no place in the week.
        [Fact]
        public async Task A_session_written_in_by_hand_goes_by_what_was_written()
        {
            AtTheGym(GymToday.AddHours(10));

            void ByHand(string title, int? hour, string trainer = "")
            {
                Seed.Attendance(Seed.User(), GymToday, null, x =>
                {
                    x.TrainGroupTitle = title;
                    x.TrainerFullName = trainer;
                    if (hour != null)
                        x.TrainGroupStartOn = new DateTime(2025, 1, 1, hour.Value, 0, 0);
                });
            }

            ByHand("Crossfit", 17, "Eleni");
            ByHand("Crossfit", 17, "Eleni");
            ByHand("Crossfit", 19, "Eleni");
            ByHand("Walk", null);

            AttendancePeriodDto period = (await AttendancesAsync()).Periods.First();

            period.TopTrainGroups.Select(x => $"{x.TrainGroupId}|{x.Title}|{x.Hour}|{x.Minute}|{x.TrainerFullName}|{x.CategoryId}|{x.CategoryColor}|{x.Count}")
                .ShouldBe(["|Crossfit|17|0|Eleni|||2", "|Crossfit|19|0|Eleni|||1", "|Walk||||||1"]);
            period.Total.ShouldBe(4);
            period.Slots.Select(x => $"{x.Hour:00}:{x.Minute:00} {x.Count}").ShouldBe(["17:00 2", "19:00 1"]);
        }

        // Ten of them, the most first; level ones by name, whatever its case.
        [Fact]
        public async Task The_ten_best_attended_groups_are_listed_the_most_first()
        {
            AtTheGym(GymToday.AddHours(10));

            for (int count = 1; count <= 11; count++)
            {
                TrainGroup group = GroupAt(8, title: $"Group {count:00}");
                for (int i = 0; i < count; i++)
                    Attended(GymToday.AddDays(-i), group);
            }
            TrainGroup level = GroupAt(8, title: "alpha");
            for (int i = 0; i < 5; i++)
                Attended(GymToday.AddDays(-i), level);

            (await AttendancesAsync()).Periods.First().TopTrainGroups.Select(x => $"{x.Title} {x.Count}")
                .ShouldBe(["Group 11 11", "Group 10 10", "Group 09 9", "Group 08 8", "Group 07 7", "Group 06 6", "alpha 5", "Group 05 5", "Group 04 4", "Group 03 3"]);
        }

        [Fact]
        public async Task A_gym_with_no_attendances_has_empty_panels()
        {
            AtTheGym(GymToday.AddHours(10));

            (await AttendancesAsync()).Periods.Select(x => $"{x.Days} {x.Total} {x.Slots.Count} {x.TopTrainGroups.Count}")
                .ShouldBe(["30 0 0 0", "90 0 0 0", "365 0 0 0"]);
        }
    }
}
