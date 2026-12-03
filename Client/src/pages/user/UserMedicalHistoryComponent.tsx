import RichTextAreaComponent from "../../components/core/text-area/RichTextAreaComponent";
import { Button } from "primereact/button";
import { useEffect, useRef, useState } from "react";
import { useUserStore } from "../../stores/UserStore";
import { UserDto } from "../../model/entities/user/UserDto";
import { useApiService } from "../../services/ApiService";
import { useTranslator } from "../../services/TranslatorService";

interface IField {
  // Brings the end of the history into view once it has loaded. The newest entry is
  // there, such as a problem the member has just written after a workout.
  isEndShown?: boolean;
}

export default function UserMedicalHistoryComponent({ isEndShown }: IField) {
  const { t } = useTranslator();
  const apiService = useApiService();
  const { userDto, updateUserDto } = useUserStore();

  const [isEditing, setIsEditing] = useState(false);
  const [isSaving, setIsSaving] = useState(false);
  const [text, setText] = useState(userDto?.medicalHistory ?? "");

  const editorRef = useRef<HTMLDivElement>(null);
  const isEndReached = useRef(false);

  // The profile loads after this mounts, so the box has to follow the store.
  useEffect(() => {
    setText(userDto?.medicalHistory ?? "");
  }, [userDto]);

  // Once, when the history arrives. The editor draws it a moment later, so the last
  // line is looked for after that rather than straight away.
  useEffect(() => {
    if (!isEndShown || isEndReached.current || !userDto?.medicalHistory) return;

    const timer = window.setTimeout(() => {
      const lastLine = editorRef.current?.querySelector(".ql-editor > :last-child");
      if (!lastLine) return;

      isEndReached.current = true;
      const isMotionReduced =
        window.matchMedia?.("(prefers-reduced-motion: reduce)").matches ?? false;
      lastLine.scrollIntoView({
        block: "center",
        behavior: isMotionReduced ? "auto" : "smooth",
      });
    }, 300);

    return () => window.clearTimeout(timer);
  }, [isEndShown, userDto?.medicalHistory]);

  const handleCancel = () => {
    setText(userDto?.medicalHistory ?? "");
    setIsEditing(false);
  };

  const handleSave = async () => {
    setIsSaving(true);
    try {
      const response = await apiService.update<UserDto>(
        "Users",
        { ...userDto, medicalHistory: text },
        userDto.id,
      );

      if (response) {
        updateUserDto(response);
        setIsEditing(false);
      }
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <div className="flex flex-column gap-3">
      <div className="flex flex-wrap align-items-center justify-content-between gap-2">
        <span className="text-color-secondary">
          {t("Anything the trainer should know before a session")}
        </span>

        <div className="flex gap-2">
          {isEditing ? (
            <>
              <Button
                label={t("Cancel")}
                icon="pi pi-times"
                text
                onClick={handleCancel}
              />
              <Button
                label={t("Save")}
                icon="pi pi-check"
                loading={isSaving}
                onClick={handleSave}
              />
            </>
          ) : (
            <Button
              label={t("Edit")}
              icon="pi pi-pencil"
              outlined
              onClick={() => setIsEditing(true)}
            />
          )}
        </div>
      </div>

      {/* Room for a real history rather than a line or two. It is the whole point of
          the tab, so it fills it. Scoped to this editor so the one in the mail page
          keeps its own size. */}
      <style>
        {`
          .medical-history .ql-editor { min-height: 45vh; }
          .medical-history .ql-container { font-size: inherit; }
        `}
      </style>

      <div
        ref={editorRef}
        className="medical-history"
      >
        <RichTextAreaComponent
          value={text}
          isEnabled={isEditing}
          // No label: the tab is already called this, and the editor's own row is
          // wanted only for the rich text / html switch.
          onChange={setText}
        />
      </div>
    </div>
  );
}
