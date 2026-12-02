using Core.Dtos.Exercise;
using Core.Dtos.User;
using Core.Translations;
using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;

namespace Core.Dtos.WorkoutPlan
{
    public class WorkoutPlanDto
    {
        public int? Id { get; set; }


        [Required(ErrorMessage = TranslationKeys._0_is_required)]
        public string Title { get; set; } = string.Empty;



        public string Description { get; set; } = string.Empty;

        public bool IsCircular { get; set; }

        // Read only here: changed through the Deactivate and Activate endpoints.
        public bool IsInactive { get; set; }



        [Required(ErrorMessage = TranslationKeys._0_is_required)]
        public string UserId { get; set; } = "";
        // Only what the plan screens show of the member, never their whole record.
        public WorkoutPlanOwnerDto? User { get; set; }



        public ICollection<ExerciseDto> Exercises { get; set; } = new Collection<ExerciseDto>();


        // Null until an admin assigns one. Start stays disabled while null.
        public int? WorkoutPlanRuleId { get; set; }
        public string WorkoutPlanRuleName { get; set; } = string.Empty;

        // Plain week number, not an FK - see WorkoutPlan.CurrentWeek.
        public int? CurrentWeek { get; set; }

        // Weeks in the assigned rule. Zero when there is no rule.
        public int WeekCount { get; set; }

        // The rule's message for CurrentWeek. Empty when blank, orphaned, or ruleless.
        public string CurrentWeekMessage { get; set; } = string.Empty;

        // Whether the rule marks CurrentWeek as a deload week. False when orphaned or ruleless.
        public bool IsDeloadWeek { get; set; }

        // Derived from the recordings - drives the grid's status column.
        public bool IsRunning { get; set; }
        public int? ElapsedSeconds { get; set; }
        public bool HasIncompleteRecording { get; set; }

        // Drives the grid's default sort.
        public DateTime? LastRecordingOn { get; set; }

        public int RecordingCount { get; set; }

        // Duration of the most recent recording. Null while one is running, and
        // null for a recording that lapsed without ever being stopped.
        public int? LastRecordingDurationSeconds { get; set; }

        public DateTime CreatedOn { get; set; }
    }
}