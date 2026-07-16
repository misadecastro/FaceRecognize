# Fixture image provenance

Every face in this directory is a **public-domain NASA photograph of a public figure**, retrieved from
Wikimedia Commons. The project constitution requires fixtures to be cleared for redistribution and forbids
real customer or employee biometric data; this file is the evidence for the first half and the reason nobody
has to guess about the second.

A biometric fixture set with unexplained faces in it is a liability. If you add an image here, add a row.

| File | Subject | Source | Basis |
|------|---------|--------|-------|
| `person-a-1.jpg` | Michael S. Hopkins, NASA astronaut — earlier official portrait | [Commons: Michael S. Hopkins.jpg](https://commons.wikimedia.org/wiki/File:Michael_S._Hopkins.jpg) | Public domain (NASA, US federal work) |
| `person-a-2.jpg` | Michael S. Hopkins — 2020 official portrait | [Commons: Mike Hopkins official portrait 2020 (cropped).jpg](https://commons.wikimedia.org/wiki/File:Mike_Hopkins_official_portrait_2020_(cropped).jpg) | Public domain (NASA, US federal work) |
| `person-b-1.jpg` | Jasmin Moghbeli, NASA astronaut | [Commons: Jasmin Moghbeli official portrait.jpg](https://commons.wikimedia.org/wiki/File:Jasmin_Moghbeli_official_portrait.jpg) | Public domain (NASA, US federal work) |
| `person-c-1.jpg` | Jonny Kim, NASA astronaut | [Commons: Jonny Kim official portrait.jpg](https://commons.wikimedia.org/wiki/File:Jonny_Kim_official_portrait.jpg) | Public domain (NASA, US federal work) |
| `multiple-faces.jpg` | ISS Expedition 73 crew — seven faces | [Commons: The official portrait of the Expedition 73 crew (iss073-s-002).jpg](https://commons.wikimedia.org/wiki/File:The_official_portrait_of_the_Expedition_73_crew_(iss073-s-002).jpg) | Public domain (NASA, US federal work) |
| `no-face.jpg` | Mars surface, Curiosity rover panorama | [Commons: PIA23341-MarsCuriosityRover-WoodlandBay-20190531.jpg](https://commons.wikimedia.org/wiki/File:PIA23341-MarsCuriosityRover-WoodlandBay-20190531.jpg) | Public domain (NASA/JPL-Caltech) |
| `corrupt.jpg` | — | Generated: first 800 bytes of `person-a-1.jpg` | Derived from a public-domain work |
| `empty.jpg` | — | Generated: zero-byte file | n/a |

## Why this pair

`person-a-1.jpg` and `person-a-2.jpg` are the same person photographed years apart — dark hair against a
flag backdrop in one, grey hair against black in the other, different pose, different lighting.

That difficulty is the point. A same-person pair shot in one session minutes apart would score high even
through a subtly broken pipeline, and the separation test would pass while proving nothing. This pair only
separates cleanly if detection, alignment, and embedding are all actually correct.

## Why NASA rather than the alternatives

Historical public-domain portraits (19th-century figures) are unimpeachable on licensing and useless in
practice — period photographic processes sit far outside AuraFace's training distribution, so a red test
would tell us nothing about our code. Synthetic faces have muddier licence provenance than they first appear,
and honest same-person pairs are hard to generate. Team photographs are forbidden, and rightly.
