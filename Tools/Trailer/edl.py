"""Schnittliste des Trailers. NUR DATEN: hier wird geschnitten, alles andere (cut.py, render.py, mix.py) liest sie.
Format und Aufrufe: README.md. Prüfen und als Tabelle ansehen: python cut.py

Zeitangaben: entweder Filmsekunden (12.5) oder ein Bild einer Einstellung ("05_Dynamit", 92), das im Schnitt mitwandert.
("05_Dynamit",) heißt: erstes Filmbild dieses Clips.
"""

FPS = 60

# ------------------------------------------------------------------------------------------------------------ Clips
# shot   Ordner unter Builds/Trailer2/shots; None = Schwarz. Fehlt er, erscheint ein Platzhalter "fehlt: NAME".
# in     erstes Quellbild (Vorgabe 0)
# out    Bild hinter dem letzten, oder statt dessen
# until  Filmsekunde, in der der nächste Clip beginnt (eine Kreuzblende dorthin wird automatisch angehängt)
# xfade  Kreuzblende vom vorigen Clip in Bildern (0 = harter Schnitt);  fade_in / fade_out  von / nach Schwarz in Bildern
# db     Pegel der Spielgeräusche dieses Clips;  mute_sounds  True = gar keine;  tail  Nachklang über den Schnitt (s)
SCHUSS = 104                       # Bilder des Kanonenschusses im Film
CLIPS = [
    {"shot": "01_All",          "in": 0,   "until": 7.0, "fade_in": 30},
    {"shot": "02_Sturz",        "in": 0,   "until": 11.0, "xfade": 20},
    {"shot": "03_Freunde",      "in": 6,   "until": 15.0},
    {"shot": "04_Werkzeug0",    "in": 30,  "until": 16.5},   # HUD: die englische Fassung nimmt 04_Werkzeug*_en
    {"shot": "04_Werkzeug1",    "in": 30,  "until": 18.0},
    {"shot": "04_Werkzeug2",    "in": 60,  "until": 19.5},   # Hieb (Bild 106) in der Mitte: vorher holt die Peitsche nur aus
    {"shot": "04_Werkzeug3",    "in": 30,  "until": 21.0},
    {"shot": "05_Dynamit",      "in": 62,  "until": 24.0},   # erste Explosion (Bild 92) auf 21,5 s
    {"shot": "06_Singular",     "in": 0,   "until": 29.0},
    {"shot": "07_Bagger",       "in": 30,  "until": 32.5},
    {"shot": "08_Bohrer",       "in": 30,  "until": 36.25},
    {"shot": "09_Krabbe",       "in": 30,  "until": 40.25},
    # ab 198: vorher sinkt der Hinterleib durch die unversehrte Wiese vor seiner Grube und kommt aus der massiven Grubenwand
    {"shot": "10_Leviathan",    "in": 198, "until": 42.0},
    {"shot": "11a_Rennen",      "in": 18,  "until": 46.0},   # ab 18: die Kamera startet im Laub
    {"shot": "12_Grube",        "in": 0,   "until": 55.0},
    {"shot": "11_Kette2",       "in": 0,   "until": 58.0},
    {"shot": "16_Meer",         "in": 0,   "until": 63.0, "xfade": 20},
    {"shot": "17_Grund",        "in": 30,  "until": 65.5},
    {"shot": "15_Krater",       "in": 175, "until": 69.0},   # ab 175: bei 168/169 klappt die Kanone ihre Rampen in einem Bild ein
    {"shot": "18_Zeitraffer",   "in": 0,   "until": 75.5},
    {"shot": "13_Laden",        "in": 2,   "until": 75.5 + 310 / 60},
    # Schuss (Bild 50) auf 81,5 s; Schnitt, wenn die Staubwelle die Crew erreicht: danach verdeckt sie das Bild
    {"shot": "14_Schuss",       "in": 0,   "until": 75.5 + 310 / 60 + SCHUSS / 60},
    {"shot": "19_Finale",       "in": 0,   "until": 87.5},   # alle 336 Bilder samt Blende ins Logo
    {"shot": None,              "in": 0,   "until": 95.0, "xfade": 30},
]

# ------------------------------------------------------------------------------------------------------------ Titel
# at, to: Beginn und Ende einschließlich Blenden. {geschweift} = Akzentfarbe, \n = neue Zeile.
# style: "gross" | "klein" | "logo" (Maße in titles.py);  y: Mitte des Blocks (0 oben … 1 unten), überschreibt den Stil
# fade_in, fade_out in Sekunden; size: Faktor auf die Schriftgröße
TITLES = [
    dict(at=1.8,  to=6.2,  y=.80, de="EIN GANZER PLANET.", en="AN ENTIRE PLANET."),
    dict(at=11.4, to=14.8, y=.20, de="VIER FREUNDE.\nEIN AUFTRAG:", en="FOUR FRIENDS.\nONE JOB:"),
    dict(at=15.2, to=17.8, y=.24, de="BAUT IHN AB.", en="MINE IT."),
    dict(at=21.2, to=23.7, y=.88, de="{KOMPLETT.}", en="{ALL OF IT.}", size=1.35),
    dict(at=29.3, to=31.8, y=.84, de="WERDET {GRÖSSER.}", en="GO {BIGGER.}"),
    dict(at=47.6, to=51.5, y=.82, de="AUTOMATISIERT {ALLES.}", en="AUTOMATE {EVERYTHING.}"),
    dict(at=58.8, to=62.8, y=.22, de="ENTDECKT,\nWAS DARUNTER LIEGT.", en="DISCOVER\nWHAT LIES BENEATH."),
    dict(at=65.9, to=68.7, y=.84, de="VOM ERSTEN LOCH …", en="FROM THE FIRST HOLE …"),
    dict(at=70.2, to=74.6, y=.84, de="… BIS ZUM {KERN.}", en="… TO THE {CORE.}"),
    dict(at=76.0, to=78.6, y=.82, de="LADEN.", en="LOAD."),
    dict(at=("14_Schuss", 50), to=82.3, y=.64, de="{FEUERN.}", en="{FIRE.}", size=1.35, fade_in=.05),
    dict(at=84.6, to=87.3, y=.82, de="BIS NICHTS MEHR ÜBRIG IST.", en="UNTIL NOTHING IS LEFT."),
    dict(at=87.9, to=95.0, style="logo", de="PLANET\n{HARVEST}", en="PLANET\n{HARVEST}",
         sub_de="Solo oder im Koop mit bis zu 4 Spielern", sub_en="Solo or co-op for up to 4 players",
         fade_in=.35, fade_out=1.0),
]

# ------------------------------------------------------------------------------------------------------------ Musik
# Schnittpunkte für music.py. Sie folgen dem Schnitt von selbst, weil sie auf Clips und Bilder zeigen; "end" setzt mix.py.
# MUSIC = Pfad zu einer fertigen WAV schaltet das Neurechnen ab.
MUSIC = None
MUSIC_DB = -5.0
CUES = {
    "dive": ("02_Sturz",), "friends": ("03_Freunde",), "drop": ("04_Werkzeug0",),
    "dynamite": ("05_Dynamit", 92), "singularity": ("06_Singular",), "implosion": ("06_Singular", 154),
    "machines": ("07_Bagger",),
    "machine_cuts": [("08_Bohrer",), ("09_Krabbe",), ("10_Leviathan",), ("10_Leviathan", 250)],
    "race": ("11a_Rennen",), "automation": ("12_Grube",), "discover": ("16_Meer",), "timelapse": ("15_Krater",),
    "cannon": ("13_Laden",), "blast": ("14_Schuss", 50), "finale": ("19_Finale", 8),
    "finale_hit": ("19_Finale", 86), "logo": (None,),
}

# -------------------------------------------------------------------------------------------------------- Geräusche
SFX_DB = -5.0                      # alle Geräusche gemeinsam
# Aus den Aufnahmeberichten nie übernehmen (Muster; handgesetzte Geräusche sind davon nicht betroffen)
SOUND_MUTE = ["Freed", "Discovery", "Toast*", "Refuse*", "Amb*", "RobotFull", "VehicleFull", "FindDiscovered",
              "SiteFreed", "Ui*"]
# Pegel je Name, zusätzlich zum Pegel des Spiels
SOUND_LEVEL = {"DynamiteBeep": -9, "BushPop": -6, "BreakStream": -3, "RobotStep*": 2, "Explosion": 2, "Implosion": 3}
# Fenster, in denen alle Geräusche leiser werden: (von, bis, dB). Hier die Stille vor dem Einschlag.
SFX_DIPS = [(("14_Schuss", 20), ("14_Schuss", 49), -12)]

# Handgesetzt. Ort: at=Filmsekunde (oder Bild), ODER shot= (mit frame=Quellbild; ohne frame ab Clipbeginn).
# name = Klang des Spiels oder file = Pfad ab Projektwurzel; db, pan (-1 … 1), dur (s; bei shot= ohne Angabe: Schleifen bis
# zum Clipende), fade_in, fade_out (s). Der Bericht enthält nur Einzelklänge; Motorschleifen müssen hier stehen.
SOUNDS = [
    dict(at=0.0, name="AmbSpace", db=17, dur=7.5, fade_in=1.5, fade_out=1.0),
    dict(shot="02_Sturz", name="AmbWindHigh", db=14, fade_in=1.5, fade_out=.2),
    dict(shot="03_Freunde", name="AmbMeadow", db=10),
    dict(shot="04_Werkzeug0", name="RotorLoad", db=5),
    dict(shot="04_Werkzeug1", name="PlasmaChargeLoop", db=3),
    dict(shot="04_Werkzeug2", name="LashLoop", db=3),
    dict(shot="04_Werkzeug3", name="HitSplitter", frame=30, db=6),
    dict(shot="07_Bagger", name="WheelRun", db=2),
    dict(shot="07_Bagger", name="WheelDig", db=3, pan=.3),
    dict(shot="08_Bohrer", name="DrillRun", db=0),
    dict(shot="08_Bohrer", name="DrillAuger", db=3),
    dict(shot="09_Krabbe", name="CrawlerRun", db=1),
    dict(shot="09_Krabbe", name="CrawlerPulse", frame=60, db=0, pan=.3),
    dict(shot="10_Leviathan", name="LeviathanSwim", db=1),
    dict(shot="11a_Rennen", name="BikeRun", db=2, pan=-.3),
    dict(shot="12_Grube", name="RobotGiantLoop", db=8),
    dict(shot="11_Kette2", name="BeamHum", db=8),
    dict(shot="16_Meer", name="AmbUnderwater", db=9, fade_in=.6, fade_out=.8),
    dict(shot="16_Meer", name="WaterRush", db=1, fade_in=.4, fade_out=1.0),
    dict(shot="16_Meer", name="PumpTowerLoop", db=-2, pan=-.3, fade_in=.4, fade_out=.8),
    dict(shot="17_Grund", name="AmbShoreSea", db=16, fade_in=.3, fade_out=.3),
    dict(shot="17_Grund", name="StepWade", frame=44, db=2, pan=.2),
    dict(shot="17_Grund", name="StepWade", frame=74, db=1, pan=.1),
    dict(shot="17_Grund", name="StepWade", frame=104, db=2, pan=.0),
    dict(shot="17_Grund", name="StepWade", frame=134, db=1, pan=-.1),
    dict(shot="15_Krater", name="CannonRumble", db=6, fade_in=.3, fade_out=.5),
    dict(shot="15_Krater", name="PlatformSink", db=4, fade_in=.2, fade_out=.5),
    dict(shot="15_Krater", name="AmbWindOpen", db=8, fade_in=.3, fade_out=.3),
    dict(shot="18_Zeitraffer", name="AmbSpace", db=15, fade_in=.5, fade_out=.6),
    dict(shot="18_Zeitraffer", name="CannonRumble", db=-2, fade_in=1.5, fade_out=1.0),
    dict(shot="13_Laden", name="CannonHum", db=0, fade_in=1.0),
    dict(shot="13_Laden", name="LoaderMove", db=8),
    dict(shot="14_Schuss", name="CannonBoom", frame=50, db=7),
    dict(shot="14_Schuss", name="CannonBang", frame=50, db=5),
    dict(shot="14_Schuss", name="CannonThunder", frame=62, db=3, dur=2.6, fade_out=1.8),
    dict(shot="19_Finale", frame=86, name="FinaleBurst", db=5, dur=4.0, fade_out=2.0),
]
