#!/usr/bin/env python3
"""
Generates the spoken lines in Assets/Resources/Voices from the list the game writes itself:

    "Builds/macOS/Stralau30.app/Contents/MacOS/Stralau 30" -batchmode -voicelines /tmp/voicelines.tsv
    python3 Tools/voices.py /tmp/voicelines.tsv

Each line is spoken with macOS speech synthesis (`say`), then pitched / filtered and encoded as Ogg
Vorbis with ffmpeg. Existing clips are kept, clips no longer in the list are deleted.
"""
import os, re, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "Voices")
SR = 22050

# profile: (say voice, words per minute, pitch factor, effect)
# The old Stralau neighbours speak English with German voices, so they get the accent and their German words right.
PROFILES = {
    "radio":    ("Daniel", 178, 1.0, "radio"),
    "sbahn":    ("Reed (German (Germany))", 165, 1.0, "radio"),
    "radio_de": ("Reed (German (Germany))", 172, 0.95, "radio"),
    "marcus":   ("Rocko (English (US))", 172, 0.94, None),
    "avgu":     ("Samantha", 182, 1.0, None),
    "schulz":   ("Grandma (German (Germany))", 150, 1.0, None),
    "becker":   ("Grandpa (German (Germany))", 158, 0.95, None),
    "guenter":  ("Rocko (German (Germany))", 148, 0.88, None),
    "ilse":     ("Shelley (German (Germany))", 148, 0.95, None),
    "chidi":    ("Reed (English (US))", 178, 0.97, None),
    "lena":     ("Moira", 180, 1.0, None),
    "emma":     ("Flo (English (US))", 190, 1.22, None),
    "noah":     ("Eddy (English (US))", 165, 1.38, None),
    "gordon":   ("Rocko (English (UK))", 162, 0.84, None),
    "yusuf":    ("Eddy (English (UK))", 180, 0.97, None),
    "lenz": ("Anna", 165, 1.0, None),
    "wolff":    ("Grandpa (German (Germany))", 140, 0.86, None),
    "klaus":    ("Reed (German (Germany))", 150, 0.86, None),
    "ingrid":   ("Grandma (German (Germany))", 155, 1.05, None),
    "petzold":  ("Rocko (German (Germany))", 150, 0.8, None),
    "maja":     ("Shelley (English (UK))", 165, 1.0, None),
    "lina":     ("Sandy (German (Germany))", 185, 1.05, None),
    "finn":     ("Eddy (German (Germany))", 185, 1.35, None),
    "leonie":   ("Flo (German (Germany))", 190, 1.3, None),
    "brandt":   ("Shelley (German (Germany))", 165, 1.0, None),
    "demir":    ("Rocko (German (Germany))", 160, 0.92, None),
    "kowalski": ("Grandpa (German (Germany))", 140, 0.9, None),
    "jamal":    ("Reed (English (UK))", 178, 0.92, None),
    "albrecht": ("Grandpa (German (Germany))", 135, 0.82, None),
    "hueseyin": ("Yelda", 150, 0.7, None),
    "ayşe":     ("Yelda", 158, 0.95, None),
    "krause":   ("Grandma (German (Germany))", 160, 1.0, None),
    "hoffmann": ("Grandma (German (Germany))", 150, 0.9, None),
    "joerg":    ("Reed (German (Germany))", 165, 0.85, None),
    "deniz":    ("Flo (German (Germany))", 182, 1.08, None),
    "tobias":   ("Rocko (German (Germany))", 172, 0.95, None),
    "senior_f1": ("Grandma (German (Germany))", 150, 0.95, None),
    "senior_f2": ("Grandma (German (Germany))", 140, 1.05, None),
    "senior_f3": ("Shelley (German (Germany))", 140, 0.82, None),
    "senior_m1": ("Grandpa (German (Germany))", 140, 0.9, None),
    "senior_m2": ("Grandpa (German (Germany))", 130, 1.0, None),
    "senior_m3": ("Rocko (German (Germany))", 140, 0.78, None),
    "nurse_anja": ("Sandy (German (Germany))", 172, 0.96, None),
    "nurse_kwame": ("Reed (English (UK))", 170, 0.85, None),
    "tv_news":  ("Daniel", 175, 1.0, "radio"),
    "runner_m": ("Eddy (German (Germany))", 205, 1.0, None),
    "runner_f": ("Flo (German (Germany))", 210, 1.08, None),
    "hanna":    ("Tessa", 192, 1.03, None),
    "kim":      ("Karen", 182, 1.0, None),
    "mila":     ("Sandy (English (US))", 186, 1.18, None),
    "mira":     ("Samantha", 188, 1.06, None),
    "bernd":    ("Grandpa (German (Germany))", 145, 0.92, None),
    "ruth":     ("Moira", 172, 0.95, None),
    "kofi":     ("Eddy (English (US))", 192, 1.02, None),
    # the secret parties (Gameplay/PartyCast.cs): generic guest voices, and one for each keeper
    "party_m1": ("Eddy (English (UK))", 182, 1.0, None),
    "party_m2": ("Rocko (English (US))", 170, 0.9, None),
    "party_m3": ("Reed (English (US))", 176, 1.06, None),
    "party_f1": ("Samantha", 186, 1.1, None),
    "party_f2": ("Shelley (English (UK))", 172, 1.02, None),
    "party_f3": ("Moira", 176, 1.12, None),
    "nadja":    ("Karen", 172, 0.9, None),
    "otto":     ("Rocko (English (UK))", 140, 0.8, None),
    "dieter":   ("Reed (English (UK))", 178, 1.08, None),
    "joana":    ("Tessa", 180, 1.1, None),
    "konstantin": ("Daniel", 160, 0.92, None),
    "ewald":    ("Grandpa (German (Germany))", 128, 0.8, None),
    "polizist": ("Rocko (German (Germany))", 172, 0.88, None),
    # the people who stay in the Dorfkirche (Gameplay/ChurchCast.cs)
    "matthes":  ("Grandpa (German (Germany))", 136, 0.86, None),
    "sophie":   ("Shelley (English (UK))", 182, 1.08, None),
    "tarek":    ("Reed (English (UK))", 170, 0.9, None),
    "kuehn":    ("Grandma (German (Germany))", 146, 1.0, None),
    # the street families (Gameplay/StreetFamilies.cs): generic neighbours, children and teenagers
    "street_m1": ("Reed (German (Germany))", 172, 0.98, None),
    "street_m2": ("Eddy (German (Germany))", 168, 0.9, None),
    "street_m3": ("Rocko (German (Germany))", 165, 0.94, None),
    "street_f1": ("Sandy (German (Germany))", 178, 1.02, None),
    "street_f2": ("Shelley (German (Germany))", 172, 1.06, None),
    "street_f3": ("Flo (German (Germany))", 180, 0.96, None),
    "kid_1":    ("Eddy (English (US))", 182, 1.32, None),
    "kid_2":    ("Flo (English (US))", 186, 1.26, None),
    "kid_3":    ("Sandy (English (US))", 160, 1.42, None),
    "teen_m":   ("Eddy (English (UK))", 190, 1.1, None),
    "teen_f":   ("Samantha", 192, 1.14, None),
    # the five secret hideouts (Gameplay/HideoutCast.cs)
    "ruediger": ("Grandpa (German (Germany))", 142, 0.96, None),
    "jule":     ("Sandy (German (Germany))", 184, 1.08, None),
    "kemal":    ("Rocko (German (Germany))", 166, 0.86, None),
    "dittmar":  ("Grandpa (German (Germany))", 132, 0.8, None),
    "paula":    ("Flo (German (Germany))", 190, 1.12, None),
    "nele":     ("Sandy (German (Germany))", 182, 1.04, None),
    "gerd":     ("Reed (German (Germany))", 152, 0.88, None),
    # Kita Seemöwe (Gameplay/KitaCast.cs)
    "jansen":   ("Anna", 168, 1.04, None),
}

KEEP_CAPS = {"THW", "DG", "OK"}


def speakable(text):
    """Small fixes so the synthesiser reads the text the way it's meant."""
    t = text.replace("Spree-PERLE", "Spree-perle").replace("…", "...")
    # shouted words in capitals would be spelled out letter by letter
    t = re.sub(r"\b[A-ZÄÖÜ]{3,}\b", lambda m: m.group(0) if m.group(0) in KEEP_CAPS else m.group(0).capitalize(), t)
    t = t.replace(" DG", " D G").replace("Nr.", "Nummer")
    return t


def ffmpeg_filter(pitch, fx):
    chain = []
    if abs(pitch - 1.0) > 1e-3:
        chain.append(f"asetrate={int(SR * pitch)},aresample={SR},atempo={1 / pitch:.4f}")
    chain.append("silenceremove=start_periods=1:start_threshold=-50dB")
    if fx == "radio":
        chain.append("highpass=f=380,lowpass=f=3100,acompressor=threshold=-20dB:ratio=4,volume=1.5")
        return f"[0:a]{','.join(chain)}[v];anoisesrc=c=pink:a=0.012:r={SR}[n];[v][n]amix=inputs=2:duration=first:normalize=0[o]"
    chain.append("loudnorm=I=-17:TP=-2")
    return f"[0:a]{','.join(chain)}[o]"


def make(key, profile, text):
    dst = os.path.join(OUT, key + ".ogg")
    if os.path.exists(dst):
        return None
    voice, rate, pitch, fx = PROFILES[profile]
    with tempfile.TemporaryDirectory() as tmp:
        aiff = os.path.join(tmp, "l.wav")
        subprocess.run(["say", "-v", voice, "-r", str(rate), "-o", aiff, "--file-format=WAVE", "--data-format=LEI16@%d" % SR, speakable(text)], check=True)
        subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", aiff, "-filter_complex", ffmpeg_filter(pitch, fx),
                        "-map", "[o]", "-ar", str(SR), "-ac", "1", "-c:a", "libvorbis", "-q:a", "3", dst], check=True)
    return key


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    rows = []
    with open(sys.argv[1], encoding="utf-8") as f:
        for line in f:
            parts = line.rstrip("\n").split("\t")
            if len(parts) == 3 and parts[1] in PROFILES:
                rows.append(parts)
            elif len(parts) == 3:
                print("no voice profile:", parts[1], "-", parts[2][:60])
    os.makedirs(OUT, exist_ok=True)
    wanted = {r[0] for r in rows}
    for name in os.listdir(OUT):
        base = name.split(".")[0]
        if base not in wanted:
            os.remove(os.path.join(OUT, name))
    with ThreadPoolExecutor(max_workers=6) as ex:
        made = [k for k in ex.map(lambda r: make(*r), rows) if k]
    print(f"{len(rows)} lines, {len(made)} new clips -> {OUT}")


if __name__ == "__main__":
    main()
