# Hollow Siege — Steam achievements

All 20 achievements the game unlocks, exactly as `Assets/Scripts/AchievementSystem.cs` sends them to Steam. The **API name must match character for character** — Steam matches it, not the display name.

Icons: `Docs/steam_assets/achievements/<API name>_achieved.png` (unlocked) and `<API name>_locked.png` (locked), 256 × 256.

For every achievement: **Hidden — no** (nothing here spoils the story the store page does not already say), **progress stat — none** (the game unlocks each one directly; no Steam stat drives them).

After adding them: Steamworks settings → **Publish** tab → publish, or none of it goes live.


## English (required)

| # | API name | Display name | Description | Icon (achieved) | Icon (locked) |
|---|---|---|---|---|---|
| 1 | `FIRST_STEPS` | First Steps | Complete the tutorial. | `FIRST_STEPS_achieved.png` | `FIRST_STEPS_locked.png` |
| 2 | `HOMESTEAD` | Homestead | Return to the camp for the first time. | `HOMESTEAD_achieved.png` | `HOMESTEAD_locked.png` |
| 3 | `SCOUTS_MAP` | Scout's Map | Upgrade the Scout's Lodge to level 2. | `SCOUTS_MAP_achieved.png` | `SCOUTS_MAP_locked.png` |
| 4 | `FIRST_BLOOD` | First Blood | Conquer your first region. | `FIRST_BLOOD_achieved.png` | `FIRST_BLOOD_locked.png` |
| 5 | `SUPPLY_LINES` | Supply Lines | Build the Storage Vault. | `SUPPLY_LINES_achieved.png` | `SUPPLY_LINES_locked.png` |
| 6 | `FOR_HIRE` | For Hire | Hire your first mercenary. | `FOR_HIRE_achieved.png` | `FOR_HIRE_locked.png` |
| 7 | `MARCH_OF_WAR` | March of War | Send your first army on a campaign. | `MARCH_OF_WAR_achieved.png` | `MARCH_OF_WAR_locked.png` |
| 8 | `VETERANS` | Veterans | Fill your entire mercenary roster (5 units). | `VETERANS_achieved.png` | `VETERANS_locked.png` |
| 9 | `STRATEGIST` | Strategist | Win an auto-battle with a Siege tactic. | `STRATEGIST_achieved.png` | `STRATEGIST_locked.png` |
| 10 | `HALFWAY` | Halfway | Conquer 12 regions. | `HALFWAY_achieved.png` | `HALFWAY_locked.png` |
| 11 | `ALTAR_HUNTER` | Altar Hunter | Purify a roadside altar. | `ALTAR_HUNTER_achieved.png` | `ALTAR_HUNTER_locked.png` |
| 12 | `EXECUTIONER` | Executioner | Perform a Glory Kill on a boss. | `EXECUTIONER_achieved.png` | `EXECUTIONER_locked.png` |
| 13 | `SHOPKEEPER_FRIEND` | The Shopkeeper's Friend | Spend 500 diamonds in the Shop. | `SHOPKEEPER_FRIEND_achieved.png` | `SHOPKEEPER_FRIEND_locked.png` |
| 14 | `PERFECT_DODGE` | Untouchable | Land a Perfect Dodge. | `PERFECT_DODGE_achieved.png` | `PERFECT_DODGE_locked.png` |
| 15 | `STACK_15` | Blood in the Air | Reach a 15-enemy Stack. | `STACK_15_achieved.png` | `STACK_15_locked.png` |
| 16 | `CITY_SIEGE` | City Siege | Conquer the Citadel Outskirts. | `CITY_SIEGE_achieved.png` | `CITY_SIEGE_locked.png` |
| 17 | `THRONE_TAKEN` | The Throne Taken | Defeat the Overlord in the Throne Room. | `THRONE_TAKEN_achieved.png` | `THRONE_TAKEN_locked.png` |
| 18 | `FULL_MAP` | Kingdom Restored | Conquer every region in Aethelgard. | `FULL_MAP_achieved.png` | `FULL_MAP_locked.png` |
| 19 | `LORE_MASTER` | Lore Master | Recover 5 lore scrolls. | `LORE_MASTER_achieved.png` | `LORE_MASTER_locked.png` |
| 20 | `DEEP_POCKETS` | Deep Pockets | Hoard 2000 diamonds at once. | `DEEP_POCKETS_achieved.png` | `DEEP_POCKETS_locked.png` |

## Українська

| API name | Name | Description |
|---|---|---|
| `FIRST_STEPS` | Перші кроки | Пройди навчання. |
| `HOMESTEAD` | Домівка | Вперше повернись до табору. |
| `SCOUTS_MAP` | Мапа Розвідника | Покращ Хижу Розвідника до 2 рівня. |
| `FIRST_BLOOD` | Перша кров | Захопи свій перший регіон. |
| `SUPPLY_LINES` | Постачання | Збудуй Сховище. |
| `FOR_HIRE` | На службу | Найми першого найманця. |
| `MARCH_OF_WAR` | Марш війни | Відправ першу армію в похід. |
| `VETERANS` | Ветерани | Наповни весь склад найманців (5 юнітів). |
| `STRATEGIST` | Стратег | Виграй авто-бій з тактикою Облога. |
| `HALFWAY` | На півдорозі | Захопи 12 регіонів. |
| `ALTAR_HUNTER` | Мисливець на Вівтарі | Очисти придорожній вівтар. |
| `EXECUTIONER` | Кат | Виконай Славне Вбивство над босом. |
| `SHOPKEEPER_FRIEND` | Друг Крамаря | Витрать 500 діамантів у Крамниці. |
| `PERFECT_DODGE` | Невразливий | Виконай Ідеальний Ухил. |
| `STACK_15` | Кров у повітрі | Досягни стеку з 15 ворогів. |
| `CITY_SIEGE` | Облога міста | Захопи Околиці Цитаделі. |
| `THRONE_TAKEN` | Трон здобуто | Перемож Володаря в Тронній залі. |
| `FULL_MAP` | Королівство відроджено | Захопи кожен регіон Етельгарду. |
| `LORE_MASTER` | Знавець Легенд | Відшукай 5 свитків легенд. |
| `DEEP_POCKETS` | Глибокі кишені | Накопич 2000 діамантів одночасно. |

## Русский

| API name | Name | Description |
|---|---|---|
| `FIRST_STEPS` | Первые шаги | Пройди обучение. |
| `HOMESTEAD` | Дом | Впервые вернись в лагерь. |
| `SCOUTS_MAP` | Карта Разведчика | Улучши Хижину Разведчика до 2-го уровня. |
| `FIRST_BLOOD` | Первая кровь | Захвати свой первый регион. |
| `SUPPLY_LINES` | Снабжение | Построй Хранилище. |
| `FOR_HIRE` | На службу | Найми первого наёмника. |
| `MARCH_OF_WAR` | Марш войны | Отправь первую армию в поход. |
| `VETERANS` | Ветераны | Заполни весь состав наёмников (5 юнитов). |
| `STRATEGIST` | Стратег | Выиграй авто-бой с тактикой Осада. |
| `HALFWAY` | На полпути | Захвати 12 регионов. |
| `ALTAR_HUNTER` | Охотник за Алтарями | Очисти придорожный алтарь. |
| `EXECUTIONER` | Палач | Соверши Славное Убийство над боссом. |
| `SHOPKEEPER_FRIEND` | Друг Торговца | Потрать 500 алмазов в Магазине. |
| `PERFECT_DODGE` | Неуловимый | Соверши Идеальный Уклон. |
| `STACK_15` | Кровь в воздухе | Достигни стека из 15 врагов. |
| `CITY_SIEGE` | Осада города | Захвати Окраины Цитадели. |
| `THRONE_TAKEN` | Трон захвачен | Победи Владыку в Тронном зале. |
| `FULL_MAP` | Королевство восстановлено | Захвати каждый регион Этельгарда. |
| `LORE_MASTER` | Знаток Легенд | Найди 5 свитков легенд. |
| `DEEP_POCKETS` | Глубокие карманы | Накопи 2000 алмазов разом. |

## Español

| API name | Name | Description |
|---|---|---|
| `FIRST_STEPS` | Primeros pasos | Completa el tutorial. |
| `HOMESTEAD` | Hogar | Vuelve al campamento por primera vez. |
| `SCOUTS_MAP` | Mapa del Explorador | Mejora la Cabaña del Explorador al nivel 2. |
| `FIRST_BLOOD` | Primera sangre | Conquista tu primera región. |
| `SUPPLY_LINES` | Suministros | Construye el Almacén. |
| `FOR_HIRE` | A sueldo | Contrata a tu primer mercenario. |
| `MARCH_OF_WAR` | Marcha de guerra | Envía a tu primer ejército en campaña. |
| `VETERANS` | Veteranos | Llena toda tu lista de mercenarios (5 unidades). |
| `STRATEGIST` | Estratega | Gana un combate automático con la táctica de Asedio. |
| `HALFWAY` | A mitad de camino | Conquista 12 regiones. |
| `ALTAR_HUNTER` | Cazador de Altares | Purifica un altar al borde del camino. |
| `EXECUTIONER` | Verdugo | Realiza una Muerte Gloriosa a un jefe. |
| `SHOPKEEPER_FRIEND` | Amigo del Tendero | Gasta 500 diamantes en la Tienda. |
| `PERFECT_DODGE` | Intocable | Realiza una Esquiva Perfecta. |
| `STACK_15` | Sangre en el aire | Alcanza una pila de 15 enemigos. |
| `CITY_SIEGE` | Asedio a la ciudad | Conquista las Afueras de la Ciudadela. |
| `THRONE_TAKEN` | Trono tomado | Derrota al Señor Supremo en la Sala del Trono. |
| `FULL_MAP` | Reino restaurado | Conquista todas las regiones de Aethelgard. |
| `LORE_MASTER` | Maestro del Saber | Recupera 5 pergaminos de saber. |
| `DEEP_POCKETS` | Bolsillos profundos | Acumula 2000 diamantes a la vez. |

## Deutsch

| API name | Name | Description |
|---|---|---|
| `FIRST_STEPS` | Erste Schritte | Absolviere das Tutorial. |
| `HOMESTEAD` | Heimstatt | Kehre erstmals ins Lager zurück. |
| `SCOUTS_MAP` | Karte des Spähers | Verbessere die Späherhütte auf Stufe 2. |
| `FIRST_BLOOD` | Erstes Blut | Erobere deine erste Region. |
| `SUPPLY_LINES` | Nachschub | Baue das Lagergewölbe. |
| `FOR_HIRE` | Anwerbung | Heuere deinen ersten Söldner an. |
| `MARCH_OF_WAR` | Marsch des Krieges | Sende dein erstes Heer auf Feldzug. |
| `VETERANS` | Veteranen | Fülle deine gesamte Söldnerliste (5 Einheiten). |
| `STRATEGIST` | Stratege | Gewinne einen Auto-Kampf mit der Belagerungstaktik. |
| `HALFWAY` | Auf halbem Weg | Erobere 12 Regionen. |
| `ALTAR_HUNTER` | Altarjäger | Reinige einen Wegaltar. |
| `EXECUTIONER` | Henker | Führe eine Ruhmestötung an einem Boss aus. |
| `SHOPKEEPER_FRIEND` | Freund des Ladenbesitzers | Gib 500 Diamanten im Laden aus. |
| `PERFECT_DODGE` | Unantastbar | Führe ein perfektes Ausweichmanöver aus. |
| `STACK_15` | Blut in der Luft | Erreiche einen 15-Feind-Stapel. |
| `CITY_SIEGE` | Stadtbelagerung | Erobere die Zitadellen-Vororte. |
| `THRONE_TAKEN` | Der Thron erobert | Besiege den Oberherrn im Thronsaal. |
| `FULL_MAP` | Königreich wiederhergestellt | Erobere jede Region Aethelgards. |
| `LORE_MASTER` | Legendenmeister | Sammle 5 Legendenrollen. |
| `DEEP_POCKETS` | Tiefe Taschen | Horte 2000 Diamanten auf einmal. |

## Français

| API name | Name | Description |
|---|---|---|
| `FIRST_STEPS` | Premiers pas | Termine le tutoriel. |
| `HOMESTEAD` | Foyer | Reviens au camp pour la première fois. |
| `SCOUTS_MAP` | Carte de l'Éclaireur | Améliore la Cabane de l'Éclaireur au niveau 2. |
| `FIRST_BLOOD` | Premier Sang | Conquiers ta première région. |
| `SUPPLY_LINES` | Ravitaillement | Construis l'Entrepôt. |
| `FOR_HIRE` | À gages | Engage ton premier mercenaire. |
| `MARCH_OF_WAR` | Marche de guerre | Envoie ta première armée en campagne. |
| `VETERANS` | Vétérans | Complète toute ta liste de mercenaires (5 unités). |
| `STRATEGIST` | Stratège | Gagne un combat auto avec la tactique de Siège. |
| `HALFWAY` | À mi-chemin | Conquiers 12 régions. |
| `ALTAR_HUNTER` | Chasseur d'Autels | Purifie un autel au bord de la route. |
| `EXECUTIONER` | Bourreau | Exécute une Frappe de Gloire sur un boss. |
| `SHOPKEEPER_FRIEND` | Ami du Marchand | Dépense 500 diamants dans la Boutique. |
| `PERFECT_DODGE` | Intouchable | Réalise une Esquive Parfaite. |
| `STACK_15` | Sang dans l'air | Atteins une pile de 15 ennemis. |
| `CITY_SIEGE` | Siège de la ville | Conquiers les Faubourgs de la Citadelle. |
| `THRONE_TAKEN` | Trône pris | Vaincs le Suzerain dans la Salle du Trône. |
| `FULL_MAP` | Royaume restauré | Conquiers chaque région d'Aethelgard. |
| `LORE_MASTER` | Maître du Savoir | Récupère 5 parchemins de savoir. |
| `DEEP_POCKETS` | Poches profondes | Accumule 2000 diamants d'un coup. |

## Polski

| API name | Name | Description |
|---|---|---|
| `FIRST_STEPS` | Pierwsze kroki | Ukończ samouczek. |
| `HOMESTEAD` | Osada | Wróć do obozu po raz pierwszy. |
| `SCOUTS_MAP` | Mapa Zwiadowcy | Ulepsz Chatę Zwiadowcy do poziomu 2. |
| `FIRST_BLOOD` | Pierwsza krew | Zdobądź swój pierwszy region. |
| `SUPPLY_LINES` | Zaopatrzenie | Zbuduj Skarbiec. |
| `FOR_HIRE` | Na żołdzie | Wynajmij pierwszego najemnika. |
| `MARCH_OF_WAR` | Marsz wojny | Wyślij pierwszą armię na wyprawę. |
| `VETERANS` | Weterani | Uzupełnij pełną listę najemników (5 jednostek). |
| `STRATEGIST` | Strateg | Wygraj auto-bitwę z taktyką Oblężenia. |
| `HALFWAY` | W połowie drogi | Zdobądź 12 regionów. |
| `ALTAR_HUNTER` | Łowca Ołtarzy | Oczyść przydrożny ołtarz. |
| `EXECUTIONER` | Kat | Wykonaj Chwalebne Zabójstwo na bossie. |
| `SHOPKEEPER_FRIEND` | Przyjaciel Kupca | Wydaj 500 diamentów w Sklepie. |
| `PERFECT_DODGE` | Nietykalny | Wykonaj Idealny Unik. |
| `STACK_15` | Krew w powietrzu | Osiągnij stos 15 wrogów. |
| `CITY_SIEGE` | Oblężenie miasta | Zdobądź Przedmieścia Cytadeli. |
| `THRONE_TAKEN` | Zdobyty Tron | Pokonaj Władcę w Sali Tronowej. |
| `FULL_MAP` | Królestwo przywrócone | Zdobądź każdy region Aethelgardu. |
| `LORE_MASTER` | Znawca Legend | Odnajdź 5 zwojów legend. |
| `DEEP_POCKETS` | Głębokie kieszenie | Nazbieraj 2000 diamentów naraz. |

The translations are the game's own, from `LocalizationManager.cs`, so Steam and the in-game text say the same thing.

