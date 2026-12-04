using AutoMapper;
using Business.Services;
using Business.Services.Email;
using Core.Dtos;
using Core.Dtos.Chart;
using Core.Dtos.Subscription;
using Core.Enums;
using Microsoft.EntityFrameworkCore;
using Core.Models;
using DataAccess;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    // Derives from ControllerBase only so the subscription and attendance panels below
    // can read the caller's claims; the rest of the page never needed it.
    public class ChartsController : ControllerBase
    {
        // The periods the attendance panels can be read over, in days back from today.
        // The page opens on the middle one.
        private static readonly int[] AttendancePeriods = [30, 90, 365];

        // How many of the best attended train groups are listed.
        private const int TopTrainGroupCount = 10;

        // The most years the subscriptions chart goes back.
        private const int MaxSubscriptionYears = 10;

        private readonly IDataService _dataService;
        private readonly IMapper _mapper;
        private readonly IEmailService _emailService;
        private readonly ISubscriptionService _subscriptionService;
        private readonly TimeProvider _timeProvider;
        //private readonly ILogger<TrainGroupDateController> _logger;

        public ChartsController(
            IDataService dataService,
            IMapper mapper,
            IEmailService emailService,
            ISubscriptionService subscriptionService,
            TimeProvider timeProvider)
        {
            _dataService = dataService;
            _mapper = mapper;
            _emailService = emailService;
            _subscriptionService = subscriptionService;
            _timeProvider = timeProvider;
        }

        [HttpGet]
        public async Task<ActionResult<ApiResponse<ChartDataDto>>> GetChartData()
        {

            DateTime now = DateTime.UtcNow;
            DateTime start = now.AddDays(-6).Date;

            List<Mail> recentMails = await _dataService.Mails
                .Where(m => m.CreatedOn >= start)
                .ToListAsync();

            List<DailyEmailCountDto> dailyEmails = Enumerable.Range(0, 7).Select(i =>
            {
                var day = start.AddDays(i);
                var count = recentMails.Count(m => m.CreatedOn.Date == day.Date);
                return new DailyEmailCountDto { Date = day, Count = count };
            }).ToList();

            int usedLast24H = await _dataService.Mails.Where(m => m.CreatedOn >= now.AddHours(-24)).CountAsync();
            int availableEmails = 500 - usedLast24H;

            //ApiDbContext dbContext = _dataService.GetDbContext();
            var users = await _dataService.Users.OrderBy(x => x.CreatedOn).ToListAsync();

            var groupedUsers = users.GroupBy(u => new { u.CreatedOn.Year, u.CreatedOn.Month });
            List<UserGrowthDto> userGrowth = new List<UserGrowthDto>();
            int cumulative = 0;

            foreach (var group in groupedUsers)
            {
                cumulative += group.Count();
                DateTime date = new DateTime(group.Key.Year, group.Key.Month, 1);
                userGrowth.Add(new UserGrowthDto { Date = date, Cumulative = cumulative });
            }

            ChartDataDto chartData = new ChartDataDto
            {
                DailyEmails = dailyEmails,
                AvailableEmails = Math.Max(availableEmails, 0), // Prevent negative
                UserGrowth = userGrowth,
                Subscriptions = await GetSubscriptionChartsAsync(),
                Attendances = await GetAttendanceChartsAsync()
            };

            return new ApiResponse<ChartDataDto>().SetSuccessResponse(chartData);
        }


        // The subscription panels, for whoever is allowed to see them. A member who
        // reaches this page gets the rest of the chart data and nothing here.
        private async Task<SubscriptionChartsDto?> GetSubscriptionChartsAsync()
        {
            if (!User.HasClaim("Permission", "SubscriptionsAdmin_View"))
                return null;

            SubscriptionChartsDto charts = new SubscriptionChartsDto();

            using ApiDbContext context = _dataService.GetDbContext();


            // Every approved grant, on the day the gym's calendar says it was approved.
            // The moment is kept in UTC, and one approved just after midnight at the gym is
            // still the evening before there: it would land in the week, month or year
            // before its own.
            List<(DateTime Day, int Amount)> approved = (await context.Subscriptions
                    .AsNoTracking()
                    .Where(x => x.Status == SubscriptionStatusEnum.APPROVED && x.DecidedOn != null)
                    .Select(x => new { DecidedOn = x.DecidedOn!.Value, x.Amount })
                    .ToListAsync())
                .Select(x => (BookingRules.GymTime(x.DecidedOn).Date, x.Amount))
                .ToList();

            int ApprovedBetween(DateTime from, DateTime to) =>
                approved.Where(x => x.Day >= from && x.Day < to).Sum(x => x.Amount);

            DateTime today = BookingRules.GymNow(_timeProvider).Date;

            // Twelve weeks and twelve months, ending with the current one, so a stretch
            // with nothing in it still shows as a gap rather than being skipped. A week
            // starts on Monday, as it does in Greece.
            DateTime thisMonday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));

            for (int i = -11; i <= 0; i++)
            {
                DateTime monday = thisMonday.AddDays(7 * i);

                charts.WeeklyApproved.Add(new SubscriptionWeekDto
                {
                    Year = monday.Year,
                    Month = monday.Month,
                    Day = monday.Day,
                    Amount = ApprovedBetween(monday, monday.AddDays(7))
                });
            }

            DateTime thisMonth = new DateTime(today.Year, today.Month, 1);

            for (int i = -11; i <= 0; i++)
            {
                DateTime month = thisMonth.AddMonths(i);

                charts.MonthlyApproved.Add(new SubscriptionMonthDto
                {
                    Year = month.Year,
                    Month = month.Month,
                    Amount = ApprovedBetween(month, month.AddMonths(1))
                });
            }

            // The years start with the first one anything was approved in. The records
            // begin there, and years of nothing before it would read as a gym nobody
            // joined rather than one that was not counting yet.
            int firstYear = approved
                .Select(x => x.Day.Year)
                .Where(x => x <= today.Year)
                .DefaultIfEmpty(today.Year)
                .Min();

            for (int year = Math.Max(firstYear, today.Year - MaxSubscriptionYears + 1); year <= today.Year; year++)
            {
                DateTime first = new DateTime(year, 1, 1);

                charts.YearlyApproved.Add(new SubscriptionYearDto
                {
                    Year = year,
                    Amount = ApprovedBetween(first, first.AddYears(1))
                });
            }

            Dictionary<Guid, int> balances = await _subscriptionService.GetAllBalancesAsync();

            charts.Buckets = new List<SubscriptionBucketDto>
            {
                new SubscriptionBucketDto { Key = "ONE_OR_LESS", Count = balances.Count(x => x.Value <= 1) },
                new SubscriptionBucketDto { Key = "TWO_TO_FIVE", Count = balances.Count(x => x.Value >= 2 && x.Value <= 5) },
                new SubscriptionBucketDto { Key = "SIX_TO_TEN", Count = balances.Count(x => x.Value >= 6 && x.Value <= 10) },
                new SubscriptionBucketDto { Key = "ELEVEN_PLUS", Count = balances.Count(x => x.Value >= 11) }
            };

            // The queue, oldest first - a request left sitting is the one worth chasing.
            DateTime nowUtc = DateTime.UtcNow;

            charts.OldestPendingRequests = (await context.Subscriptions
                .AsNoTracking()
                .Include(x => x.User)
                .Where(x => x.Status == SubscriptionStatusEnum.PENDING)
                .OrderBy(x => x.CreatedOn)
                .Take(5)
                .ToListAsync())
                .Select(x => new SubscriptionPendingRequestDto
                {
                    Id = x.Id,
                    UserId = x.UserId.ToString(),
                    FullName = (x.User.FirstName + " " + x.User.LastName).Trim(),
                    RequestedAmount = x.RequestedAmount ?? 0,
                    WaitingDays = Math.Max(0, (int)(nowUtc - x.CreatedOn).TotalDays)
                })
                .ToList();

            List<Guid> debtorIds = balances
                .Where(x => x.Value < 0)
                .OrderBy(x => x.Value)
                .Take(5)
                .Select(x => x.Key)
                .ToList();

            if (debtorIds.Count > 0)
            {
                List<User> debtors = await context.Users
                    .Where(x => debtorIds.Contains(x.Id))
                    .ToListAsync();

                charts.TopDebtors = debtorIds
                    .Select(id => new { Id = id, User = debtors.FirstOrDefault(x => x.Id == id) })
                    .Where(x => x.User != null)
                    .Select(x => new SubscriptionDebtorDto
                    {
                        UserId = x.Id.ToString(),
                        FullName = (x.User!.FirstName + " " + x.User!.LastName).Trim(),
                        Balance = balances[x.Id]
                    })
                    .ToList();
            }


            return charts;
        }


        // The attendance panels, for whoever may read the attendances themselves - the
        // claim the attendances list asks for - so nothing shows here that the list would
        // not. A member gets the rest of the page and nothing here.
        private async Task<AttendanceChartsDto?> GetAttendanceChartsAsync()
        {
            if (!User.HasClaim("Permission", "TrainGroups_View"))
                return null;

            // Days by the gym's calendar. An attendance is kept as the day it was for, at
            // midnight, so the two compare as they are stored.
            DateTime today = BookingRules.GymNow(_timeProvider).Date;
            DateTime tomorrow = today.AddDays(1);
            DateTime earliest = today.AddDays(1 - AttendancePeriods.Max());

            using ApiDbContext context = _dataService.GetDbContext();

            var attendances = await context.TrainGroupΑttendances
                .AsNoTracking()
                .Where(x => x.AttendanceDate >= earliest && x.AttendanceDate < tomorrow)
                .Select(x => new
                {
                    x.AttendanceDate,
                    x.TrainGroupId,
                    x.TrainGroupTitle,
                    x.TrainGroupStartOn,
                    x.TrainerFullName
                })
                .ToListAsync();

            List<int> trainGroupIds = attendances
                .Where(x => x.TrainGroupId != null)
                .Select(x => x.TrainGroupId!.Value)
                .Distinct()
                .ToList();

            Dictionary<int, TrainGroup> trainGroups = await context.TrainGroups
                .AsNoTracking()
                .Include(x => x.Trainer)
                .Include(x => x.TrainGroupCategory)
                .Where(x => trainGroupIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id);

            AttendanceChartsDto charts = new AttendanceChartsDto();

            foreach (int days in AttendancePeriods)
            {
                DateTime from = today.AddDays(1 - days);

                var period = attendances.Where(x => x.AttendanceDate >= from).ToList();

                charts.Periods.Add(new AttendancePeriodDto
                {
                    Days = days,
                    Total = period.Count,

                    // The day of the week, and the clock the session starts at - the one the
                    // calendar shows, so the grid reads like the timetable. A session written
                    // in by hand with no time has no place in it.
                    Slots = period
                        .Where(x => HasClock(x.TrainGroupStartOn))
                        .GroupBy(x => (Day: x.AttendanceDate.DayOfWeek, Clock: ShownClock(x.TrainGroupStartOn)))
                        .Select(x => new AttendanceSlotDto
                        {
                            DayOfWeek = (int)x.Key.Day,
                            Hour = x.Key.Clock.Hours,
                            Minute = x.Key.Clock.Minutes,
                            Count = x.Count()
                        })
                        .OrderBy(x => x.Hour)
                        .ThenBy(x => x.Minute)
                        .ThenBy(x => x.DayOfWeek)
                        .ToList(),

                    // A group still there counts as itself, under the name it has now, however
                    // often it was renamed. One since deleted, or a session written in by
                    // hand, goes by what was copied down on the day.
                    TopTrainGroups = period
                        .GroupBy(x => x.TrainGroupId is int id && trainGroups.ContainsKey(id)
                            ? (TrainGroupId: x.TrainGroupId, Title: "", Clock: (TimeSpan?)null, Trainer: "")
                            : (TrainGroupId: (int?)null, Title: x.TrainGroupTitle, Clock: HasClock(x.TrainGroupStartOn) ? ShownClock(x.TrainGroupStartOn) : (TimeSpan?)null, Trainer: x.TrainerFullName))
                        .Select(x => x.Key.TrainGroupId is int id
                            ? TopTrainGroup(trainGroups[id], x.Count())
                            : new AttendanceTrainGroupDto
                            {
                                Title = x.Key.Title,
                                Hour = x.Key.Clock?.Hours,
                                Minute = x.Key.Clock?.Minutes,
                                TrainerFullName = x.Key.Trainer,
                                Count = x.Count()
                            })
                        .OrderByDescending(x => x.Count)
                        .ThenBy(x => x.Title, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(x => x.Hour)
                        .ThenBy(x => x.Minute)
                        .Take(TopTrainGroupCount)
                        .ToList()
                });
            }

            return charts;
        }

        private static AttendanceTrainGroupDto TopTrainGroup(TrainGroup trainGroup, int count)
        {
            TimeSpan clock = ShownClock(trainGroup.StartOn);

            return new AttendanceTrainGroupDto
            {
                TrainGroupId = trainGroup.Id,
                Title = trainGroup.Title,
                Hour = clock.Hours,
                Minute = clock.Minutes,
                TrainerFullName = (trainGroup.Trainer.FirstName + " " + trainGroup.Trainer.LastName).Trim(),
                CategoryId = trainGroup.TrainGroupCategoryId,
                CategoryColor = trainGroup.TrainGroupCategory?.Color ?? string.Empty,
                Count = count
            };
        }

        // The clock a page shows for a time of day as it is stored. Sqlite hands it back
        // with no kind, and the json converter runs ToUniversalTime over it on the way out,
        // so the numbers sent from here take the same step (BookingRules.SessionStart does
        // too). Otherwise the grid and the calendar would disagree on a computer not on UTC.
        private static TimeSpan ShownClock(DateTime storedTime) => storedTime.ToUniversalTime().TimeOfDay;

        // A session written in by hand may have been given no time, and its clock is then
        // the empty date.
        private static bool HasClock(DateTime storedTime) => storedTime != default;
    }
}
