import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { Dialog } from "primereact/dialog";
import { Button } from "primereact/button";
import { Tag } from "primereact/tag";
import { Badge } from "primereact/badge";
import { Skeleton } from "primereact/skeleton";
import { useApiService } from "../../services/ApiService";
import { useTranslator } from "../../services/TranslatorService";
import { formatUserName } from "../../services/UserNameService";
import { useTrainGroupAttendanceStore } from "../../stores/TrainGroupAttendanceStore";
import { TimeSlotResponseDto } from "../../model/TimeSlotResponseDto";
import { TrainGroupParticipantDto } from "../../model/entities/train-group-participant/TrainGroupParticipantDto";
import { DataTableDto } from "../../model/datatable/DataTableDto";
import { TrainGroupDateTypeEnum } from "../../enum/TrainGroupDateTypeEnum";
import UserChipComponent from "../../components/core/user/UserChipComponent";
import CategoryTagComponent from "../../components/core/category/CategoryTagComponent";
import SubscriptionBalanceTag from "../subscription/SubscriptionBalanceTag";
import {
  durationMinutes,
  endClock,
  formatClock,
  formatLongDay,
  fromUtcDay,
} from "../train-group-booking/BookingDates";

// Below PrimeFlex's md breakpoint the dialog takes the whole screen.
const PHONE_QUERY = "(max-width: 767px)";

// A quiet grey tag. None of the themes gives a "secondary" tag a colour of its own - it
// comes out in the loud primary colour - so the grey is drawn with PrimeFlex's surface
// classes, which win over the theme and follow it between light and dark.
const NEUTRAL_TAG = "surface-ground border-1 surface-border";

const useIsPhone = (): boolean => {
  const [isPhone, setIsPhone] = useState(
    () => window.matchMedia?.(PHONE_QUERY).matches ?? false,
  );

  useEffect(() => {
    const query = window.matchMedia?.(PHONE_QUERY);
    if (!query) return;

    const onChange = () => setIsPhone(query.matches);
    query.addEventListener("change", onChange);
    return () => query.removeEventListener("change", onChange);
  }, []);

  return isPhone;
};

interface IField {
  visible: boolean;
  // The session as the day's list has it: hours, places, trainer and whether it is
  // called off. The page reads the day again after a change, so this is always the
  // session as it is now.
  slot: TimeSlotResponseDto | undefined;
  category?: { name: string; color: string };
  // Midnight UTC of the day the calendar is on.
  selectedDate: Date;
  // Bumped by the page when the attendances dialog closes, so the list shows them.
  refreshToken: number;
  canEdit: boolean;
  onHide: () => void;
  onTakeAttendances: () => void;
  // Each answers whether the change went through.
  onDisable: () => Promise<boolean>;
  onEnable: () => Promise<boolean>;
}

// What a session on the admin calendar is on its day: which group, when, who teaches
// it, how full it is, and everyone who holds a place that day, with what they have left
// and whether their attendance is taken. It used to be the group's greyed-out form over
// a grid of ten rows a page, with no word of which day it was.
export default function TrainGroupSessionDialogComponent({
  visible,
  slot,
  category,
  selectedDate,
  refreshToken,
  canEdit,
  onHide,
  onTakeAttendances,
  onDisable,
  onEnable,
}: IField) {
  const { t } = useTranslator();
  const apiService = useApiService();
  const navigate = useNavigate();
  const isPhone = useIsPhone();
  const { setTrainGroupParticipants } = useTrainGroupAttendanceStore();

  const [isConfirmVisible, setConfirmVisible] = useState(false);
  const [isBusy, setBusy] = useState(false);

  // The members of the session last loaded, with the session they belong to. Another
  // session shows placeholders until its own arrive; the same one keeps its list while
  // it is read again.
  const sessionKey = slot ? `${slot.trainGroupId}|${selectedDate.getTime()}` : "";
  const [loaded, setLoaded] = useState<{
    key: string;
    rows: TrainGroupParticipantDto[] | null;
  }>({ key: "", rows: null });

  useEffect(() => {
    if (!visible || !slot) return;

    let isCurrent = true;
    const key = sessionKey;

    const dto = new DataTableDto<TrainGroupParticipantDto>();
    // Everyone who holds a place that day, on one page. The grid this replaces showed
    // ten at a time, and taking attendances offered only the ten on screen.
    dto.rows = 1000;
    dto.filters = [
      {
        fieldName: "TrainGroupId",
        value: slot.trainGroupId.toString(),
        filterType: "equals",
      },
      {
        fieldName: "ParticipantGridSelectedDate",
        value: selectedDate.toISOString(),
        filterType: "custom",
      },
    ];

    apiService
      .getDataGrid<TrainGroupParticipantDto>("TrainGroupParticipants", dto)
      .then((response) => {
        if (!isCurrent) return;

        // A failed read has already said so in a message; the list is left empty
        // rather than claiming nobody is booked.
        if (!response) {
          setLoaded({ key, rows: null });
          return;
        }

        const rows = [...response.data].sort((a, b) =>
          formatUserName(a.user).localeCompare(formatUserName(b.user), "el"),
        );
        setLoaded({ key, rows });
        // Taking attendances ticks off these same members.
        setTrainGroupParticipants(rows);
      });

    return () => {
      isCurrent = false;
    };
  }, [visible, sessionKey, refreshToken]);

  if (!slot) return <></>;

  const isLoading = loaded.key !== sessionKey;
  const rows = isLoading ? null : loaded.rows;
  const presentCount = rows?.filter((x) => x.hasAttendance).length ?? 0;

  const day = fromUtcDay(selectedDate.toISOString());
  const hours =
    durationMinutes(slot.duration) > 0
      ? `${formatClock(slot.startOn)}–${endClock(slot.startOn, slot.duration)}`
      : formatClock(slot.startOn);
  const when = `${formatLongDay(day)} · ${hours}`;

  const isCancelled = slot.isUnavailableTrainGroup;
  const max = slot.maxParticipants;
  const booked = max === undefined ? undefined : max - slot.spotsLeft;
  const isFull = max !== undefined && slot.spotsLeft <= 0;

  // On a fixed day every place is for that one day. Otherwise a member without a date
  // of their own comes every week (or month).
  const fixedDayId = slot.recurrenceDates.find(
    (x) => x.isOneOff && x.trainGroupDateType === TrainGroupDateTypeEnum.FIXED_DAY,
  )?.trainGroupDateId;
  const isRecurring = (participant: TrainGroupParticipantDto) =>
    !participant.selectedDate && participant.trainGroupDateId !== fixedDayId;

  const handleDisable = async () => {
    setBusy(true);
    const isDone = await onDisable();
    setBusy(false);
    if (isDone) setConfirmVisible(false);
  };

  const handleEnable = async () => {
    setBusy(true);
    await onEnable();
    setBusy(false);
  };

  // On a phone the buttons sit in the dialog's footer, where the theme gives each a right
  // margin; m-0 leaves the spacing to the gaps. The two smaller ones share a row when
  // their labels fit side by side and take a row each when they do not (a larger text
  // size, a longer language) - rather than cutting the label off.
  const phoneRowButton = isPhone ? "flex-auto m-0" : undefined;

  const takeAttendancesButton = (
    <Button
      label={t("Take attendances")}
      icon="pi pi-check-square"
      onClick={onTakeAttendances}
      className={isPhone ? "w-full m-0" : undefined}
    />
  );

  const editButton = canEdit && (
    <Button
      label={isPhone ? t("Edit") : t("Edit group")}
      icon="pi pi-pencil"
      outlined
      severity="secondary"
      onClick={() =>
        navigate(`/administrator/train-groups/${slot.trainGroupId}/edit`)
      }
      className={phoneRowButton}
    />
  );

  // Calling the session off is the one thing here that members notice, so it stays a
  // quiet red and asks first. Calling it back on needs no question.
  const dayButton =
    canEdit &&
    (isCancelled ? (
      <Button
        label={isPhone ? t("Enable") : t("Enable for this day")}
        icon="pi pi-calendar-plus"
        outlined
        severity="success"
        loading={isBusy}
        onClick={handleEnable}
        className={phoneRowButton}
      />
    ) : (
      <Button
        label={isPhone ? t("Disable") : t("Disable for this day")}
        icon="pi pi-calendar-times"
        text
        severity="danger"
        onClick={() => setConfirmVisible(true)}
        className={phoneRowButton}
      />
    ));

  const header = (
    <div className="flex flex-column gap-1 min-w-0">
      <div className="flex flex-wrap align-items-center gap-2">
        {category && (
          <CategoryTagComponent name={category.name} color={category.color} />
        )}
        {booked !== undefined && (
          <Tag
            rounded
            icon="pi pi-users"
            severity={isFull ? "warning" : undefined}
            className={isFull ? undefined : `${NEUTRAL_TAG} text-color`}
            value={`${booked} / ${max} ${t("places")}${isFull ? ` · ${t("Full")}` : ""}`}
          />
        )}
        {isCancelled && (
          <Tag
            rounded
            icon="pi pi-calendar-times"
            severity="danger"
            value={t("Cancelled for this day")}
          />
        )}
      </div>

      <span className="text-xl font-bold line-height-2">{slot.title}</span>
      <span className="text-base font-normal text-color-secondary">{when}</span>

      {slot.trainer?.firstName || slot.trainer?.lastName ? (
        <UserChipComponent
          user={slot.trainer}
          className="text-sm font-normal text-color-secondary mt-1"
        />
      ) : null}

      {!isPhone && (
        <div className="flex flex-wrap align-items-center gap-2 mt-3">
          {takeAttendancesButton}
          {editButton}
          <span className="flex-1" />
          {dayButton}
        </div>
      )}
    </div>
  );

  const phoneFooter = (
    <div className="flex flex-column gap-2 pt-2">
      {takeAttendancesButton}
      {canEdit && (
        <div className="flex flex-wrap gap-2">
          {editButton}
          {dayButton}
        </div>
      )}
    </div>
  );

  return (
    <>
      <Dialog
        visible={visible}
        onHide={onHide}
        header={header}
        footer={isPhone ? phoneFooter : undefined}
        maximized={isPhone}
        // Without a handler PrimeReact reads `maximized` once, when it first shows, and
        // a window resized (or a tablet turned) across the phone width kept the old
        // size. With one it follows the prop. There is no maximize button to call it.
        onMaximize={() => {}}
        style={isPhone ? undefined : { width: "45rem", maxWidth: "95vw" }}
        draggable={false}
        resizable={false}
        modal
        blockScroll
        appendTo={document.body}
        pt={{ header: { className: "align-items-start" } }}
      >
        {isCancelled && (
          <p className="m-0 mb-3 text-sm text-color-secondary line-height-3">
            {t(
              "It does not show on the booking page on this day. The bookings of the members stay.",
            )}
          </p>
        )}

        <div className="flex align-items-center justify-content-between gap-2 pb-2">
          <span className="font-semibold flex align-items-center gap-2">
            {t("Participants")}
            {rows && (
              <Badge
                value={rows.length}
                severity={rows.length > 0 ? undefined : "secondary"}
              />
            )}
          </span>
          {rows && rows.length > 0 && (
            <span className="text-sm text-color-secondary">
              {t("Present")}: {presentCount}
            </span>
          )}
        </div>

        {isLoading && (
          <div className="flex flex-column gap-2 pb-2">
            <Skeleton height="2.5rem" />
            <Skeleton height="2.5rem" />
            <Skeleton height="2.5rem" />
          </div>
        )}

        {rows && rows.length === 0 && (
          <p className="m-0 py-3 text-color-secondary border-top-1 surface-border">
            {t("Nobody is booked on this day")}
          </p>
        )}

        {rows?.map((participant) => (
          <div
            key={participant.id}
            className="flex flex-wrap align-items-center gap-2 py-2 border-top-1 surface-border"
          >
            <UserChipComponent
              user={participant.user}
              isStatusColorShown
              className="flex-1"
            />

            <div
              className={`flex flex-wrap align-items-center gap-2 ${isPhone ? "w-full" : ""}`}
              style={isPhone ? { paddingLeft: "2.5rem" } : undefined}
            >
              <span className="text-sm text-color-secondary white-space-nowrap">
                <i
                  className={`pi ${isRecurring(participant) ? "pi-sync" : "pi-calendar"} mr-1 text-xs`}
                  aria-hidden="true"
                />
                {isRecurring(participant)
                  ? t("Recurring booking")
                  : t("Single session")}
              </span>

              <span className="flex align-items-center gap-1">
                <span className="text-sm text-color-secondary">
                  {t("Remaining")}
                </span>
                <SubscriptionBalanceTag balance={participant.subscriptionBalance} />
              </span>

              {participant.hasAttendance ? (
                <Tag
                  rounded
                  severity="success"
                  icon="pi pi-check"
                  value={t("Attended")}
                />
              ) : (
                // Not "absent": nobody has said they were away, attendance simply has
                // not been taken yet.
                <Tag
                  rounded
                  className={`${NEUTRAL_TAG} text-color-secondary`}
                  value={t("No record")}
                />
              )}
            </div>
          </div>
        ))}

        {slot.description?.trim() && (
          <div
            className="surface-ground border-round p-3 mt-3 text-sm line-height-3"
            style={{ whiteSpace: "pre-line" }}
          >
            <span className="font-semibold">{t("Description")}</span>
            {" · "}
            {slot.description.trim()}
          </div>
        )}
      </Dialog>

      <Dialog
        visible={isConfirmVisible}
        onHide={() => setConfirmVisible(false)}
        header={t("Disable this session for the day?")}
        style={{ width: "28rem", maxWidth: "95vw" }}
        draggable={false}
        resizable={false}
        modal
        appendTo={document.body}
        footer={
          <div>
            <Button
              label={t("No")}
              text
              onClick={() => setConfirmVisible(false)}
            />
            <Button
              label={t("Yes, disable")}
              icon="pi pi-calendar-times"
              severity="danger"
              loading={isBusy}
              onClick={handleDisable}
            />
          </div>
        }
      >
        <p className="m-0 font-semibold">
          {slot.title} · {when}
        </p>
        <p className="mt-2 mb-0 line-height-3 text-color-secondary">
          {t(
            "It will not show on the booking page on this day. The bookings of the members stay and no email is sent, so let them know yourself.",
          )}
        </p>
      </Dialog>
    </>
  );
}
