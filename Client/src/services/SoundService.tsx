// Short sounds made in the browser with Web Audio, so there is no file to download.
//
// A browser lets a page make sound only after the person has tapped it. unlockSound()
// is therefore called straight from a tap, before anything is awaited. A sound can
// then play once the server has answered, or later while the page stays open.

let audioContext: AudioContext | undefined;

export const unlockSound = (): void => {
  try {
    if (!audioContext) audioContext = new AudioContext();
    if (audioContext.state === "suspended") void audioContext.resume();
  } catch {
    // A browser without Web Audio stays silent.
  }
};

interface Tone {
  frequency: number; // Hz
  at: number; // seconds after the sound starts
  length: number; // seconds
}

const playTones = (tones: Tone[]): void => {
  const context = audioContext;
  if (!context || context.state === "closed") return;

  const start = context.currentTime + 0.02;

  for (const tone of tones) {
    const oscillator = context.createOscillator();
    const volume = context.createGain();
    const begin = start + tone.at;
    const end = begin + tone.length;

    oscillator.type = "sine";
    oscillator.frequency.value = tone.frequency;

    // A quick rise and a long fade, like a soft bell rather than a beep.
    volume.gain.setValueAtTime(0.0001, begin);
    volume.gain.exponentialRampToValueAtTime(0.3, begin + 0.02);
    volume.gain.exponentialRampToValueAtTime(0.0001, end);

    oscillator.connect(volume);
    volume.connect(context.destination);
    oscillator.start(begin);
    oscillator.stop(end + 0.05);
  }
};

// Two notes falling a major third, E5 then C5: the week goes lighter.
export const playDeloadSound = (): void =>
  playTones([
    { frequency: 659.25, at: 0, length: 0.5 },
    { frequency: 523.25, at: 0.22, length: 0.7 },
  ]);
