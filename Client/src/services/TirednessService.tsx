// How tired a member got in a workout, as they answer it after Stop: 1 to 20 in five
// bands of four, green for light, amber for medium, red for hard. The dialog and the
// grid of recordings both draw it from here, so they always agree.
export const TIREDNESS_BANDS = [
  { label: "Very light", severity: "success" },
  { label: "Light", severity: "success" },
  { label: "Moderate", severity: "warning" },
  { label: "Hard", severity: "danger" },
  { label: "Exhausting", severity: "danger" },
] as const;

export const NUMBERS_PER_BAND = 4;

export const tirednessBandOf = (tiredness: number) =>
  TIREDNESS_BANDS[
    Math.min(
      TIREDNESS_BANDS.length - 1,
      Math.max(0, Math.floor((tiredness - 1) / NUMBERS_PER_BAND)),
    )
  ];
