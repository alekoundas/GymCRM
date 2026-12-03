using Core.Translations;
using System.ComponentModel.DataAnnotations;

namespace Core.Dtos.WorkoutPlanRecording
{
    // The member's answers in the dialog after Stop.
    public class WorkoutPlanFeedbackRequestDto
    {
        public const int LeastTiredness = 1;
        public const int MostTiredness = 20;
        public const int LongestProblem = 2000;

        // How tired they got, from 1 (very light) to 20 (exhausting). Nothing sent reads
        // as 0, which is refused like any other number outside the scale.
        [Range(LeastTiredness, MostTiredness, ErrorMessage = TranslationKeys.Invalid_data_provided)]
        public int Tiredness { get; set; }

        // What went wrong, in their own words. Empty when all went well. The client stops
        // the box at the limit, so only a hand-made request ever meets this message.
        [StringLength(LongestProblem, ErrorMessage = TranslationKeys.Invalid_data_provided)]
        public string? Problem { get; set; }
    }
}
