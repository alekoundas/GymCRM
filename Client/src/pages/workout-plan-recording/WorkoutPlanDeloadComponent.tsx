import type { CSSProperties } from "react";
import { Tag } from "primereact/tag";
import { useTranslator } from "../../services/TranslatorService";
import { withAlpha } from "../../services/CategoryColorService";

// A deload week is shown in a calm teal: a lighter week, not a warning. It is the
// teal of the category colours, which keeps 3:1 against every theme's card. Text
// stays in the theme's own colour on a light tint of it, as category labels do.
export const DELOAD_COLOR = "#0d9488";

// What the Start dialog says for a deload week the trainer wrote nothing for. The
// banner during the workout says nothing in that case.
export const DEFAULT_DELOAD_MESSAGE =
  "Train lighter this week, with less weight and good form";

const tintStyle: CSSProperties = {
  background: withAlpha(DELOAD_COLOR, 0.16),
  border: `1px solid ${withAlpha(DELOAD_COLOR, 0.5)}`,
  color: "var(--text-color)",
};

// The pinned banner has exercises scrolling under it, so the tint is laid over the
// card colour instead of letting them show through.
const pinnedStyle: CSSProperties = {
  ...tintStyle,
  background: `linear-gradient(${withAlpha(DELOAD_COLOR, 0.16)}, ${withAlpha(DELOAD_COLOR, 0.16)}), var(--surface-card)`,
};

// Two lines at most on the banner; the full text is in the plan's week message.
const clampStyle: CSSProperties = {
  display: "-webkit-box",
  WebkitLineClamp: 2,
  WebkitBoxOrient: "vertical",
  overflow: "hidden",
};

export function WorkoutPlanDeloadTagComponent({
  className,
}: {
  className?: string;
}) {
  const { t } = useTranslator();

  return (
    <Tag
      value={t("Deload")}
      className={className}
      style={tintStyle}
    />
  );
}

interface IField {
  weekNumber: number;
  // What the trainer wrote for the week. When it is blank, the Start dialog shows
  // DEFAULT_DELOAD_MESSAGE and the banner shows no text.
  message?: string;
  // The banner at the top of the plan while the workout runs; otherwise the panel
  // at the top of the Start dialog.
  isPinned?: boolean;
}

export default function WorkoutPlanDeloadComponent({
  weekNumber,
  message,
  isPinned,
}: IField) {
  const { t } = useTranslator();

  // The banner repeats only what the trainer wrote. The Start dialog, read before the
  // weights are picked, falls back to the default line.
  const trainerText = message?.trim() ?? "";
  const text = trainerText || (isPinned ? "" : t(DEFAULT_DELOAD_MESSAGE));

  // Slides down into place when it appears, unless the phone asks for less motion.
  const isMotionReduced =
    window.matchMedia?.("(prefers-reduced-motion: reduce)").matches ?? false;

  const className = isPinned
    ? "sticky top-0 z-2 flex align-items-start gap-3 p-3 mb-3 border-round shadow-2" +
      (isMotionReduced ? "" : " fadeinup animation-duration-500 animation-ease-out")
    : "flex align-items-start gap-3 p-3 mb-3 border-round";

  return (
    <div
      className={className}
      style={isPinned ? pinnedStyle : tintStyle}
      role={isPinned ? "status" : undefined}
      title={isPinned && text ? text : undefined}
    >
      <i
        className="pi pi-angle-double-down text-2xl flex-none"
        style={{ color: DELOAD_COLOR }}
      />
      <div className="flex flex-column gap-1 min-w-0">
        <div className="flex flex-wrap align-items-baseline column-gap-2">
          <span className="text-lg font-semibold">{t("Deload week")}</span>
          <span className="text-color-secondary">
            {t("Week")} {weekNumber}
          </span>
        </div>
        {text && (
          <span
            className="line-height-3"
            style={{
              whiteSpace: "pre-line",
              overflowWrap: "anywhere",
              ...(isPinned ? clampStyle : {}),
            }}
          >
            {text}
          </span>
        )}
      </div>
    </div>
  );
}
