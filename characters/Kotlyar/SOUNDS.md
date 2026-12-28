# Звуки Котляра: звідки записи

## З версії 0.8.0: звуки, які вибрав автор

| Файл | Звідки | Що звучить | Що змінено |
|---|---|---|---|
| Powerful Cannon Shot 02 (487887) | Pixabay, Universfield | shot1-4 (основа), blast, slam (лише низ) | обрізано, чотири висоти тону, коротший хвіст |
| Heavy Shot Sound (477215) | Pixabay, SoundTaker | blast | обрізано до 2 с, згасання |
| Heavy Object Falling (291096) | Pixabay, Universfield | death: падіння гармати й лат | обрізано, трохи нижчий тон |
| Air or Steam Pressure Release (29600) | Pixabay, freesound_community | gust, death | перші 1,7 с, згасання |
| Steam Hissing (386157) | Pixabay, Dragon-Studio | gust, death | обрізано, підмішано тихо |
| Kotlyar-Shot | власний звук автора | shot1-4 (різкий початок) | чотири висоти тону |
| Kotlyar-Fist, Kotlyar-Fist-V3 | власний звук автора | attack1-4, slam, select | висота тону, удар на 0,26 с |
| Kotlyar-Guard | власний звук автора | visor (захист) | лише гучність |
| 15-Plate | власний звук автора | gasp1-3, slam, death | обрізано, приглушено гул 116 Гц |
| 12-Piston | власний звук автора | power, load (вага затвора) | обрізано |
| 10-Valve | власний звук автора | hiss1-2 (приріст Тиску) | дві висоти тону |
| 11-Purge | власний звук автора | boil (Кипіння) | згасання |
| 08-Leak | власний звук автора | death (останнє сичання) | тихо |

Файли з Pixabay: [Pixabay Content License](https://pixabay.com/service/license-summary/), отримано 2026-12-28; у моді вони лише зведені й перероблені, вихідних файлів у моді та репозиторії немає. Число в дужках – номер звуку на Pixabay. Власні звуки автора зроблено за допомогою генератора звуку (AudioGen).

Решта звуків (cast, swing, whistle, click, більша частина load) і тихі підкладки – записи CC0 нижче та власна пара.

## Записи CC0

Усі записи — CC0 (суспільне надбання), за позначкою ліцензії на archive.org кожного набору, перевірено 2026-12-28. Обробка в усіх однакова: вирізано потрібний шматок, змінено швидкість (0,6–1,05), підрізано низ/верх, скорочено хвіст, зведено разом і вирівняно гучність. Сирі файли в гру й у репозиторій не входять.

| Набір (сторінка) | Автор | Записи | Де використано |
|---|---|---|---|
| [The Free Firearm Sound Effects Library](https://archive.org/details/the-free-firearm-sound-effects-library-by-still-north-media) | Still North Media | W_29P (Tikka T3 .30-06), B_24P (Springfield 1917), E_25P (Arisaka) | shot1-4, blast |
| те саме | те саме | M_13 (затвор Mosin), P_6 (магазин PPSh) | load |
| те саме | те саме | M_21P (Mosin); N_30P, K_22P (12 калібр); O_6 (Benelli Nova) | лише варіанти B, C |
| [SSE Library: GUNS](https://archive.org/details/SSE_Library_GUNS) | USC Cinema / Sunset Editorial | squad firing 37mm anti tank guns; 6 inch navel cannon; Cocking bolt action rifle; Cocking a rifle | shot1-4, blast, load, click |
| те саме | те саме | 50 cal Browning; Slide breech pistol | лише варіант C |
| [Red Library: Guns Artillery](https://archive.org/details/Red_Library_Guns_Artillery) | те саме | R12-07 Artillery Single Shots; R12-38 Large Artillery Gun | shot1-4, blast |
| [SSE Library: WEAPONS](https://archive.org/details/SSE_Library_WEAPONS) | те саме | metal armor helmet open & close; Whip whoosh | attack, slam, gasp, visor, load, cast, power, select, death; swing |
| те саме | те саме | Hitting large object with sword | лише варіант B |
| [SSE Library: FIGHT](https://archive.org/details/SSE_Library_FIGHT) | те саме | Thumps on the head with steel pipe; Body hit and crash | attack, slam, gasp, select |
| те саме | те саме | Two men fighting with shovels; Fist crack | лише варіант B |
| [SSE Library: METAL](https://archive.org/details/SSE_Library_METAL) | те саме | Metal foley for car crash; Metal hits against metal; Heavy metal objets crashing on stone floor; Metal objects hitting and fall; Small metal and glass objects fall | attack, slam, gasp, death |
| те саме | те саме | Man falling on car hood; Car crash sweetener sideswiping fender | лише варіанти B, C |
| [SSE Library: DOORS](https://archive.org/details/SSE_Library_DOORS) | те саме | Jail door | attack, slam, visor, load, power, death |
| те саме | те саме | Shaking prison cell door | лише варіант C |
| [SSE Library: DIRT & SAND](https://archive.org/details/SSE_Library_DIRT_SAND) | те саме | Digging with shovel | cast1-4 |
| [Red Library: Bells, Horns, Whistles](https://archive.org/details/Red_Library_Bells_Horns_Whistles) | те саме | R20-36 Boat Steam Whistle | whistle, select |
| [Red Library: Metal](https://archive.org/details/Red_Library_Metal) | те саме | R08-55 Metal Clanks | лише варіант C |

Пара (hiss, vent, gust, boil і пара всередині інших звуків) — власна, з версії 0.7.1 (steamstems.py).
