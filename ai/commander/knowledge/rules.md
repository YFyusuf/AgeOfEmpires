# Game rules (hand-written, numbers come from the catalog)

Each `## id` section becomes one knowledge record. Never type a number here: use a placeholder
(`{{unit:soldier.stats.max_health}}`, `{{building:house.population_bonus}}`,
`{{progression:stronghold_level_2.cost.wood}}`, `{{node:tree.amount}}`, `{{code:population_per_unit}}`)
so the text always matches the game data. `aliases_tr:` lists Turkish search terms.

## rule_population
title: Population and capacity
aliases_tr: nüfus, nufus, kapasite, nüfus sınırı, ev, yer, nüfus dolu
Every unit uses {{code:population_per_unit}} population slot. A unit cannot be queued when used
population equals the population capacity. A completed House adds {{building:house.population_bonus}}
capacity. Reaching Stronghold level {{progression:stronghold_level_2.to_level}} adds {{progression:stronghold_level_2.population_bonus}} and level {{progression:stronghold_level_3.to_level}}
adds {{progression:stronghold_level_3.population_bonus}}. The population slot and the resources are
reserved when a unit is added to a production queue, not when it appears. A dead unit frees its slot.

## rule_production_queue
title: Unit production and queues
aliases_tr: üretim, kuyruk, birim üret, eğit, asker üret, yetiştir, sıra
The Town Center trains Workers and Builders. The Barracks trains Soldiers and Archers. Each
production building trains one unit at a time from its own queue and there is no queue length limit.
Cost and population are charged when the order is queued. If the unit cannot spawn, or the building is
destroyed, the remaining orders are refunded. A Worker takes {{unit:worker.production_time_s}} s and
the other units {{unit:soldier.production_time_s}} s to produce.

## rule_resources_gathering
title: Resources and gathering
aliases_tr: kaynak, odun, taş, altın, yiyecek, toplama, ekonomi, işçi topla
There are four resources: wood, stone, gold and food. Workers gather wood from trees, stone from
rocks, gold from gold rocks and food from fruit trees. A Worker collects
{{unit:worker.abilities.0.amount}} units every {{unit:worker.abilities.0.interval_s}} s. Each node holds
{{node:tree.amount}} units and disappears when empty. Gathered resources are added to the player's
stockpile immediately (there is no drop-off trip; a deliberate simplification). Each player starts with
{{economy:starting_resources.wood}} of every resource.

## rule_fog_of_war
title: Fog of war and visibility
aliases_tr: sis, görüş, görünürlük, keşif, düşman nerede, gizli, savaş sisi
A player only sees the area around their own units and buildings. Enemy units, buildings and
resources outside that area are hidden. The AI commander receives only what the player can currently
see, so it cannot report hidden enemy positions or the enemy economy. Production spawn points and House
locations must be in visible areas. Scouting with units reveals more of the map.

## rule_combat_counters
title: Combat and unit counters
aliases_tr: savaş, saldırı, karşıtlık, güçlü, zayıf, okçuya karşı, askere karşı, hasar
Soldiers fight in melee and Archers shoot from range. A Soldier deals
x{{unit:soldier.bonus_vs.0.damage_multiplier}} damage against Archers, so Soldiers counter Archers.
Archers have a longer attack range ({{unit:archer.stats.attack.range}}) than Soldiers
({{unit:soldier.stats.attack.range}}) and can damage them before they close in. Workers and Builders
cannot attack. Units automatically attack visible enemy units that come close.

## rule_stronghold_progression
title: Stronghold upgrades (progression)
aliases_tr: kale yükseltme, seviye atlama, gelişim, teknoloji, araştırma, yükselt, çağ
The Stronghold is the progression building and can reach level {{building:stronghold.max_level}}.
Upgrades are instant once paid. Each level grows the base area by x{{building:stronghold.base_area.growth_per_level}},
increases the Stronghold's vision and grants extra population capacity. Level {{progression:stronghold_level_2.to_level}} costs
{{progression:stronghold_level_2.cost.wood}} wood and {{progression:stronghold_level_2.cost.stone}} stone;
level {{progression:stronghold_level_3.to_level}} costs {{progression:stronghold_level_3.cost.wood}} wood and {{progression:stronghold_level_3.cost.stone}} stone.

## rule_house_construction
title: Building Houses
aliases_tr: ev yap, ev inşa, inşaat, yapı, inşaatçı, bina kur
Builders construct Houses. A House costs {{building:house.cost.wood}} wood and takes
{{building:house.build_time_s}} s once the Builder reaches the site. The site must be visible and within
{{code:max_house_build_distance_from_builder}} units of the Builder. A Builder works on one House at a time.

## rule_auto_patrol
title: Automatic Stronghold patrol
aliases_tr: devriye, nöbet, savunma, otomatik devriye, kale savunması
When a player has at least {{building:stronghold.auto_patrol.min_soldiers}} Soldiers, a fraction
({{building:stronghold.auto_patrol.patrol_fraction}}) of them automatically patrols the Stronghold area
and engages visible enemies nearby. A manual order takes a Soldier out of the patrol.

## rule_win_condition
title: Victory and defeat (win / lose condition)
aliases_tr: kazanma, kazanmak, kaybetme, kaybetmek, oyun sonu, yenilgi, zafer, maç sonu
Buildings have health and can be attacked; idle units attack the nearest visible enemy element (unit,
archer tower or building). A Stronghold is made of one building per level (the main building plus one per upgrade), each
adding the same amount of health; the parts collapse one by one as it takes damage. A player is defeated
when their Stronghold falls, i.e. when every building of its current level is destroyed; the other player
wins. Destroyed production buildings refund their remaining queue. Destroyed Houses remove their
population capacity.

## rule_archer_towers
title: Archer towers (garrison)
aliases_tr: okçu kulesi, okcu kulesi, kule, garnizon, savunma kulesi
Idle Archers automatically go into archer towers on the Stronghold's inner fence line; each tower holds
three Archers and a new tower is raised when all towers are full, so more Archers means more towers. Archers
inside a tower shoot farther than in the field and cannot be hit directly: attacks hit the tower. A tower's health
is the sum of the health of the Archers inside it, and the tower is destroyed when they all die. A direct
order to an Archer brings it out of its tower.
