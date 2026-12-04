import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { Button } from "primereact/button";
import { Chip } from "primereact/chip";
import { Dialog } from "primereact/dialog";
import { InputTextarea } from "primereact/inputtextarea";
import { Message } from "primereact/message";
import { useApiService } from "../../services/ApiService";
import { useTranslator } from "../../services/TranslatorService";
import { TokenService } from "../../services/TokenService";
import { WorkoutPlanRecordingDto } from "../../model/entities/workout-plan-recording/WorkoutPlanRecordingDto";
import {
  NUMBERS_PER_BAND,
  TIREDNESS_BANDS,
  tirednessBandOf,
} from "../../services/TirednessService";
import { formatDuration } from "./WorkoutPlanRecordingGridComponent";

// The server's limit. The box stops there, so the member never meets its message.
const LONGEST_PROBLEM = 2000;

// The day the workout started, as the medical history will put it.
const formatDay = (value: string): string => {
  const date = new Date(value);
  const pad = (number: number) => number.toString().padStart(2, "0");
  return `${pad(date.getDate())}/${pad(date.getMonth() + 1)}/${date.getFullYear()}`;
};

// A band's label beside its four numbers. Room for the longest, "Εξαντλητική".
const scaleRowStyle = {
  display: "grid",
  gridTemplateColumns: "5.75rem repeat(4, minmax(0, 1fr))",
  gap: "0.375rem",
  alignItems: "center",
};

interface IField {
  // The workout that was just stopped. The dialog is open while it is set.
  recording: WorkoutPlanRecordingDto | null;
  // Whose workout it is, named to an admin who stopped it for the member.
  memberName?: string;
  onClose: () => void;
}

// After Stop: how tired the member got, then whether anything went wrong. The workout
// has already stopped, so skipping or closing loses nothing but the answers. An admin who
// stopped a member's workout at the desk answers for the member, or skips.
export default function WorkoutPlanFeedbackDialogComponent({
  recording,
  memberName,
  onClose,
}: IField) {
  const { t } = useTranslator();
  const apiService = useApiService();
  const navigate = useNavigate();

  const [tiredness, setTiredness] = useState<number | null>(null);
  const [hadProblem, setHadProblem] = useState<boolean | null>(null);
  const [problem, setProblem] = useState("");
  // What is missing is shown once Save is pressed, not while the member is still choosing.
  const [isSaveTried, setSaveTried] = useState(false);
  const [isSaving, setSaving] = useState(false);

  // Every workout starts with a blank dialog.
  useEffect(() => {
    setTiredness(null);
    setHadProblem(null);
    setProblem("");
    setSaveTried(false);
  }, [recording?.id]);

  const isTirednessMissing = tiredness === null;
  const isChoiceMissing = hadProblem === null;
  const isProblemMissing = hadProblem === true && problem.trim() === "";

  // Somebody else's workout: an admin answering for the member. The questions still
  // speak to the member, as the admin asks them across the desk.
  const isForMember =
    recording !== null &&
    recording.userId.toLowerCase() !== TokenService.getUserId()?.toLowerCase();

  // Where the history with the new problem can be seen: the member's own profile, or the
  // member's profile in the admin pages for an admin allowed to open it there.
  const historyLink = !isForMember
    ? "/users/profile?tab=medical-history"
    : TokenService.isUserAllowed("Users_View")
      ? `/administrator/users/${recording?.userId}/profile?tab=medical-history`
      : null;
  const opensHistory = hadProblem === true && historyLink !== null;

  const onSkip = () => {
    if (!isSaving) onClose();
  };

  const onSave = async () => {
    setSaveTried(true);
    if (!recording?.id || tiredness === null || isChoiceMissing || isProblemMissing)
      return;

    setSaving(true);
    const saved = await apiService.saveWorkoutPlanFeedback(
      recording.id,
      tiredness,
      hadProblem ? problem.trim() : undefined,
    );
    setSaving(false);

    // When it fails the error is on screen, and the dialog stays to try again or skip.
    if (!saved) return;

    onClose();
    // The profile reads the member afresh as it opens, so the tab shows the new entry
    // and a later Save there cannot put the old text back over it.
    if (opensHistory && historyLink) navigate(historyLink);
  };

  const header = recording && (
    <div className="flex flex-column gap-1">
      <span>{t("Workout complete")}</span>
      <span className="flex align-items-center gap-2 text-sm font-normal text-color-secondary">
        <i className="pi pi-clock text-sm" />
        <span>
          {recording.workoutPlanTitle} · {formatDuration(recording.durationSeconds)}
        </span>
      </span>
    </div>
  );

  const footer = (
    <div className="flex flex-wrap justify-content-end gap-2">
      <Button
        label={t("Skip")}
        text
        disabled={isSaving}
        onClick={onSkip}
      />
      <Button
        label={opensHistory ? t("Save and open history") : t("Save")}
        icon={opensHistory ? "pi pi-arrow-right" : "pi pi-check"}
        iconPos={opensHistory ? "right" : "left"}
        loading={isSaving}
        onClick={onSave}
      />
    </div>
  );

  const renderScale = () => (
    <div
      role="group"
      aria-labelledby="feedback-tiredness"
      className="flex flex-column gap-2"
    >
      {TIREDNESS_BANDS.map((band, bandIndex) => (
        <div key={band.label} style={scaleRowStyle}>
          <span className="text-xs text-color-secondary">{t(band.label)}</span>
          {Array.from({ length: NUMBERS_PER_BAND }, (_, i) => {
            const value = bandIndex * NUMBERS_PER_BAND + i + 1;
            const isSelected = value === tiredness;
            return (
              <Button
                key={value}
                type="button"
                label={String(value)}
                severity={isSelected ? band.severity : "secondary"}
                outlined={!isSelected}
                aria-pressed={isSelected}
                className="p-0 justify-content-center"
                style={{ height: "2.75rem" }}
                disabled={isSaving}
                onClick={() => setTiredness(value)}
              />
            );
          })}
        </div>
      ))}
    </div>
  );

  return (
    <Dialog
      header={header}
      visible={recording !== null}
      style={{ width: "min(92vw, 30rem)" }}
      footer={footer}
      draggable={false}
      onHide={onSkip}
    >
      {recording && (
        <div className="flex flex-column gap-4">
          {/* As in the Start dialog: the admin is told whose answers these are before
              the questions, which speak to the member. */}
          {isForMember && memberName && (
            <Message
              severity="info"
              className="w-full justify-content-start"
              text={`${t("You are answering for the member")}: ${memberName}`}
            />
          )}
          <div className="flex flex-column gap-2">
            <div className="flex flex-wrap align-items-baseline justify-content-between column-gap-3 row-gap-1">
              <span
                id="feedback-tiredness"
                className="font-semibold"
              >
                {t("How tired did you get today?")}
              </span>
              <span className="text-sm text-color-secondary">
                {tiredness === null
                  ? t("Pick from 1 to 20")
                  : `${tiredness} · ${t(tirednessBandOf(tiredness).label)}`}
              </span>
            </div>
            {renderScale()}
            {isSaveTried && isTirednessMissing && (
              <small className="p-error">{t("Choose how tired you got")}</small>
            )}
          </div>

          <div className="flex flex-column gap-2 border-top-1 surface-border pt-3">
            <span className="font-semibold">
              {t("How did it go? Was there any problem?")}
            </span>
            <div
              style={{
                display: "grid",
                gridTemplateColumns: "repeat(2, minmax(0, 1fr))",
                gap: "0.5rem",
              }}
            >
              <Button
                type="button"
                label={t("All good")}
                icon={
                  "pi pi-check-circle" +
                  (hadProblem === false ? "" : " text-green-500")
                }
                severity={hadProblem === false ? "success" : "secondary"}
                outlined={hadProblem !== false}
                aria-pressed={hadProblem === false}
                className="px-2 justify-content-center"
                disabled={isSaving}
                onClick={() => setHadProblem(false)}
              />
              <Button
                type="button"
                label={t("I had a problem")}
                icon={
                  "pi pi-exclamation-triangle" +
                  (hadProblem === true ? "" : " text-orange-500")
                }
                severity={hadProblem === true ? "warning" : "secondary"}
                outlined={hadProblem !== true}
                aria-pressed={hadProblem === true}
                className="px-2 justify-content-center"
                disabled={isSaving}
                onClick={() => setHadProblem(true)}
              />
            </div>
            {isSaveTried && isChoiceMissing && (
              <small className="p-error">
                {t("Tell us if everything went well")}
              </small>
            )}

            {hadProblem === true && (
              <div className="flex flex-column gap-2 mt-1">
                {/* What the entry will start with. The server writes it from the
                    workout itself, so it is shown here and cannot be changed. */}
                <Chip
                  icon="pi pi-calendar"
                  label={`${formatDay(recording.startedOn)} · ${recording.workoutPlanTitle}`}
                  className="align-self-start text-sm"
                />
                <InputTextarea
                  value={problem}
                  rows={3}
                  autoResize
                  autoFocus
                  maxLength={LONGEST_PROBLEM}
                  placeholder={t(
                    "For example, my right shoulder hurt on the presses after the third set",
                  )}
                  aria-label={t("I had a problem")}
                  className="w-full"
                  invalid={isSaveTried && isProblemMissing}
                  disabled={isSaving}
                  onChange={(e) => setProblem(e.target.value)}
                />
                <small className="text-color-secondary">
                  {isForMember
                    ? t("It goes at the end of the medical history of the member")
                    : t("It goes at the end of your medical history")}
                </small>
                {isSaveTried && isProblemMissing && (
                  <small className="p-error">{t("Write what happened")}</small>
                )}
              </div>
            )}
          </div>
        </div>
      )}
    </Dialog>
  );
}
