// Short sounds made in the browser with Web Audio, so there is no file to download.
//
// A browser lets a page make sound only after the person has tapped it. unlockSound()
// is therefore called straight from a tap, before anything is awaited, and while a
// workout runs every tap calls it again (unlockSoundOnTaps). A sound can then play
// once the server has answered, or an hour later while the page stays open.

interface Tone {
  frequency: number; // Hz
  at: number; // seconds after the sound starts
  length: number; // seconds
}

let audioContext: AudioContext | undefined;

// A sound asked for while the browser still holds sound back, as it does on a page
// nobody has tapped since it loaded. It plays at the next tap if that comes soon.
// Much later the message has long been read, and a sound then would only puzzle.
let waitingSound: { tones: Tone[]; volume: number; until: number } | undefined;
const WAIT_MS = 30 * 1000;

const getContext = (): AudioContext | undefined => {
  if (audioContext && audioContext.state !== "closed") return audioContext;

  try {
    audioContext = new AudioContext();
    return audioContext;
  } catch {
    // A browser without Web Audio stays silent.
    return undefined;
  }
};

const schedule = (context: AudioContext, tones: Tone[], volume: number): void => {
  const start = context.currentTime + 0.02;

  for (const tone of tones) {
    const oscillator = context.createOscillator();
    const gain = context.createGain();
    const begin = start + tone.at;
    const end = begin + tone.length;

    oscillator.type = "sine";
    oscillator.frequency.value = tone.frequency;

    // A quick rise and a long fade, like a soft bell rather than a beep.
    gain.gain.setValueAtTime(0.0001, begin);
    gain.gain.exponentialRampToValueAtTime(volume, begin + 0.02);
    gain.gain.exponentialRampToValueAtTime(0.0001, end);

    oscillator.connect(gain);
    gain.connect(context.destination);
    oscillator.start(begin);
    oscillator.stop(end + 0.05);
  }
};

const playWaitingSound = (context: AudioContext): void => {
  const sound = waitingSound;
  waitingSound = undefined;
  if (sound && Date.now() <= sound.until) schedule(context, sound.tones, sound.volume);
};

export const unlockSound = (): void => {
  const context = getContext();
  if (!context) return;

  if (context.state === "running") {
    playWaitingSound(context);
    return;
  }

  // "suspended", or "interrupted" on an iPhone that was locked or left for another app.
  context
    .resume()
    .then(() => playWaitingSound(context))
    .catch(() => undefined);
};

// Keeps sound allowed while a workout runs. Any tap will do, so a page reloaded during
// the workout is ready again after the first one, and so is an iPhone that paused the
// sound while it was locked. Returns the function that stops listening.
export const unlockSoundOnTaps = (): (() => void) => {
  const events = ["touchend", "click", "keydown"];
  for (const name of events) window.addEventListener(name, unlockSound, true);

  return () => {
    for (const name of events) window.removeEventListener(name, unlockSound, true);
  };
};

const playTones = (tones: Tone[], volume: number): void => {
  const context = getContext();
  if (!context) return;

  if (context.state === "running") {
    schedule(context, tones, volume);
    return;
  }

  // Held back for now, so it waits for the next tap. Asked at once as well: Chrome
  // allows it on a page that was tapped at least once.
  waitingSound = { tones, volume, until: Date.now() + WAIT_MS };
  context
    .resume()
    .then(() => playWaitingSound(context))
    .catch(() => undefined);
};

// Two notes falling a major third, E5 then C5: the week goes lighter.
export const playDeloadSound = (): void =>
  playTones(
    [
      { frequency: 659.25, at: 0, length: 0.5 },
      { frequency: 523.25, at: 0.22, length: 0.7 },
    ],
    0.3,
  );

// Three notes rising, E5 G5 C6, played twice: an hour done. Louder than the deload
// sound, which plays in the member's hand at Start. This one may have to carry
// across the gym.
export const playHourSound = (): void =>
  playTones(
    [0, 1.1].flatMap((at) => [
      { frequency: 659.25, at, length: 0.4 },
      { frequency: 783.99, at: at + 0.15, length: 0.4 },
      { frequency: 1046.5, at: at + 0.3, length: 0.8 },
    ]),
    0.5,
  );
