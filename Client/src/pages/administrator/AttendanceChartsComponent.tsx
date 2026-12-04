import { CSSProperties, Fragment, useState } from "react";
import { Card } from "primereact/card";
import { Tag } from "primereact/tag";
import { SelectButton } from "primereact/selectbutton";
import { ProgressBar } from "primereact/progressbar";
import { useTranslator } from "../../services/TranslatorService";
import { LocalStorageService } from "../../services/LocalStorageService";
import {
  categoryColorOf,
  NO_CATEGORY_COLOR,
} from "../../services/CategoryColorService";
import { CategoryDotComponent } from "../../components/core/category/CategoryTagComponent";
import {
  AttendanceChartsDto,
  AttendancePeriodDto,
  AttendanceTrainGroupDto,
} from "../../model/core/chart/AttendanceCharts";

interface IField {
  attendances: AttendanceChartsDto;
}

// What the panels open on, of the three periods the server sends.
const DEFAULT_DAYS = 90;

// Monday first, as the week runs in Greece. DayOfWeek counts Sunday as 0.
const WEEK = [1, 2, 3, 4, 5, 6, 0];

// The charts page's accent (#60A5FA), as channels so a cell can take it at any strength.
const ACCENT_RGB = "96, 165, 250";

// Above this strength a cell is mostly accent, and the theme's own text colour can be
// too light on it; a dark one reads there in light and dark themes alike.
const STRONG_CELL = 0.6;

// The times stay put while a narrow screen scrolls the days sideways. The shadows cover
// the gap after them and their own edges too, so the cells passing under don't show
// through, not even as a hairline where an edge falls between two pixels.
const PINNED = "sticky left-0 z-1 surface-card";
const PINNED_STYLE: CSSProperties = {
  boxShadow: "3px 0 0 var(--surface-card), 0 0 0 2px var(--surface-card)",
};

const clock = (hour: number, minute: number): string =>
  `${hour.toString().padStart(2, "0")}:${minute.toString().padStart(2, "0")}`;

// A count as the app's language writes it: 1.234 in Greek.
const number = (value: number): string =>
  value.toLocaleString(LocalStorageService.getLanguage() ?? "el");

// Busiest days and hours, and the best attended train groups, over the last 30, 90 or
// 365 days - one selector for both, since they answer the same question two ways.
export default function AttendanceChartsComponent({ attendances }: IField) {
  const { t } = useTranslator();
  const [days, setDays] = useState(DEFAULT_DAYS);

  const language = LocalStorageService.getLanguage() ?? "el";

  // 2 Jan 2000 was a Sunday, so day 0 lands on Sunday as DayOfWeek has it.
  const weekday = (dayOfWeek: number, form: "short" | "long"): string =>
    new Date(2000, 0, 2 + dayOfWeek).toLocaleDateString(language, {
      weekday: form,
    });

  const period: AttendancePeriodDto | undefined =
    attendances.periods.find((x) => x.days === days) ?? attendances.periods[0];

  if (!period) return <></>;

  const empty = (
    <p className="m-0 text-color-secondary">
      {t("No attendances in this period")}.
    </p>
  );

  return (
    <Card
      className="h-full"
      title={
        <div className="flex flex-wrap align-items-center justify-content-between gap-2">
          <span>{t("Attendances")}</span>
          <SelectButton
            value={period.days}
            onChange={(e) => e.value && setDays(e.value)}
            options={attendances.periods.map((x) => ({
              label: t("_0_days").replace("{0}", x.days.toString()),
              value: x.days,
            }))}
          />
        </div>
      }
      subTitle={t("_0_attendances").replace("{0}", number(period.total))}
    >
      {/* Side by side only on wide screens: next to the admin menu a laptop's page is too
          narrow for the whole week and the list both. */}
      <div className="grid">
        <div className="col-12 xl:col-7">
          <h4 className="mt-0 mb-2">{t("Busiest days and hours")}</h4>
          {period.slots.length === 0 ? (
            empty
          ) : (
            <WeekGrid
              period={period}
              weekday={weekday}
              totalLabel={t("Total")}
              cellTitle={(count) =>
                t("_0_attendances").replace("{0}", number(count))
              }
            />
          )}
        </div>

        <div className="col-12 xl:col-5">
          <h4 className="mt-0 mb-2">{t("Top train groups")}</h4>
          {period.topTrainGroups.length === 0 ? (
            empty
          ) : (
            <TopTrainGroups
              groups={period.topTrainGroups}
              deletedLabel={t("Deleted")}
            />
          )}
        </div>
      </div>
    </Card>
  );
}

interface IWeekGrid {
  period: AttendancePeriodDto;
  weekday: (dayOfWeek: number, form: "short" | "long") => string;
  totalLabel: string;
  cellTitle: (count: number) => string;
}

// A timetable: the days across, the times sessions start at down the side, each cell
// as strong as it is busy. Only times that had anybody get a row.
function WeekGrid({ period, weekday, totalLabel, cellTitle }: IWeekGrid) {
  const counts = new Map<string, number>();
  const times: { hour: number; minute: number }[] = [];

  // The server sends them in time order, so the rows come out in it too.
  for (const slot of period.slots) {
    counts.set(`${slot.dayOfWeek}|${slot.hour}|${slot.minute}`, slot.count);
    if (!times.some((x) => x.hour === slot.hour && x.minute === slot.minute))
      times.push({ hour: slot.hour, minute: slot.minute });
  }

  const countAt = (dayOfWeek: number, hour: number, minute: number): number =>
    counts.get(`${dayOfWeek}|${hour}|${minute}`) ?? 0;

  const busiest = Math.max(...period.slots.map((x) => x.count), 1);

  const cellStyle = (count: number): CSSProperties => {
    const strength = 0.15 + (0.85 * count) / busiest;
    return {
      background: `rgba(${ACCENT_RGB}, ${strength.toFixed(2)})`,
      color: strength >= STRONG_CELL ? "#0b1f3a" : "var(--text-color)",
    };
  };

  const dayTotal = (dayOfWeek: number): number =>
    period.slots
      .filter((x) => x.dayOfWeek === dayOfWeek)
      .reduce((sum, x) => sum + x.count, 0);

  const timeTotal = (hour: number, minute: number): number =>
    period.slots
      .filter((x) => x.hour === hour && x.minute === minute)
      .reduce((sum, x) => sum + x.count, 0);

  // The grid is as wide as the week needs and never narrower than the card: the pinned
  // times can only stay inside their own grid's box. The padding keeps the scrollbar off
  // the totals.
  return (
    <div className="overflow-x-auto pb-2">
      <div
        className="w-max min-w-full"
        style={{
          display: "grid",
          gridTemplateColumns: "auto repeat(7, minmax(1.75rem, 1fr)) auto",
          gap: "3px",
        }}
      >
        <span
          className={PINNED}
          style={PINNED_STYLE}
        />
        {WEEK.map((day) => (
          <span
            key={day}
            className="text-center text-sm text-color-secondary pb-1"
            title={weekday(day, "long")}
          >
            {weekday(day, "short")}
          </span>
        ))}
        <span className="text-center text-sm text-color-secondary pb-1 px-1">
          {totalLabel}
        </span>

        {times.map(({ hour, minute }) => (
          <Fragment key={`${hour}:${minute}`}>
            <span
              className={`flex align-items-center text-sm text-color-secondary pr-2 ${PINNED}`}
              style={PINNED_STYLE}
            >
              {clock(hour, minute)}
            </span>
            {WEEK.map((day) => {
              const count = countAt(day, hour, minute);
              return (
                <div
                  key={day}
                  className={`flex align-items-center justify-content-center border-round text-sm py-2 ${count === 0 ? "surface-ground" : "font-medium"}`}
                  style={count === 0 ? undefined : cellStyle(count)}
                  title={`${weekday(day, "long")} ${clock(hour, minute)} · ${cellTitle(count)}`}
                >
                  {count === 0 ? "" : number(count)}
                </div>
              );
            })}
            <span className="flex align-items-center justify-content-center text-sm font-bold px-1">
              {number(timeTotal(hour, minute))}
            </span>
          </Fragment>
        ))}

        <span
          className={`flex align-items-center text-sm text-color-secondary pr-2 pt-1 ${PINNED}`}
          style={PINNED_STYLE}
        >
          {totalLabel}
        </span>
        {WEEK.map((day) => (
          <span
            key={day}
            className="text-center text-sm font-bold pt-1"
          >
            {number(dayTotal(day))}
          </span>
        ))}
        {/* No grand total here: the card's own total also counts sessions written in
            with no time, which have no cell, and two totals that differ would read as
            a mistake. */}
        <span />
      </div>
    </div>
  );
}

interface ITopTrainGroups {
  groups: AttendanceTrainGroupDto[];
  deletedLabel: string;
}

function TopTrainGroups({ groups, deletedLabel }: ITopTrainGroups) {
  const most = Math.max(...groups.map((x) => x.count), 1);

  return (
    <ul className="list-none p-0 m-0">
      {groups.map((group, index) => {
        // A group that is still there wears its category's colour; one that is gone
        // is marked as the attendances list marks it.
        const isGone = group.trainGroupId == null;
        const details = [
          group.hour == null || group.minute == null
            ? ""
            : clock(group.hour, group.minute),
          group.trainerFullName,
        ]
          .filter((x) => x !== "")
          .join(" · ");

        // Names wrap rather than get cut off, and the count rides on its bar: next to the
        // admin menu a phone leaves the list only a few words wide.
        return (
          <li
            key={`${group.trainGroupId ?? group.title}|${group.hour}|${group.minute}|${index}`}
            className="flex align-items-baseline gap-2 py-2 border-bottom-1 surface-border"
          >
            <span
              className="flex-none text-sm text-color-secondary text-right"
              style={{ width: "1.25rem" }}
            >
              {index + 1}
            </span>

            <div
              className="flex-1"
              style={{ minWidth: 0 }}
            >
              <div className="flex align-items-center gap-2">
                {!isGone && (
                  <CategoryDotComponent
                    color={
                      group.categoryId == null
                        ? NO_CATEGORY_COLOR
                        : categoryColorOf({
                            id: group.categoryId,
                            color: group.categoryColor,
                          })
                    }
                  />
                )}
                <span
                  className="font-medium"
                  style={{ overflowWrap: "anywhere" }}
                >
                  {group.title}
                </span>
              </div>

              {(isGone || details) && (
                <div className="flex flex-wrap align-items-center column-gap-2 row-gap-1 text-sm text-color-secondary">
                  {isGone && (
                    <Tag
                      severity="warning"
                      value={deletedLabel}
                    />
                  )}
                  {details && <span>{details}</span>}
                </div>
              )}

              <div className="flex align-items-center gap-2 mt-1">
                <ProgressBar
                  value={Math.round((100 * group.count) / most)}
                  showValue={false}
                  style={{ height: "6px" }}
                  className="flex-1"
                />
                <span className="flex-none font-bold">{number(group.count)}</span>
              </div>
            </div>
          </li>
        );
      })}
    </ul>
  );
}
