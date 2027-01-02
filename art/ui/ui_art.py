"""Pit UI art generator: the UI kit, item and skill icons, and ui.manifest.json (Plan 05 Task 2, the full set, in the
look Yura approved as sample v3d).

Usage: python3 -I ui_art.py <outdir> [--wear]   (--wear: the v2 wear on frames, buttons, slots and tracks)
<outdir> is an art root like Assets/_Pit/Art: writes <outdir>/UI/*.png, <outdir>/Icons/Items/<key>.png,
<outdir>/Icons/Skills/<key>.png and <outdir>/UI/ui.manifest.json (its file paths are relative to <outdir>).
Every sprite is drawn at 1 art px = 1 texture px (pixels per unit 32); seeded, so a run is reproducible.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import icons  # noqa: E402
import icons_armor_rank0  # noqa: E402
import icons_p06m4  # noqa: E402
import icons_p06m5  # noqa: E402
import icons_p06m6  # noqa: E402
import icons_p06m7  # noqa: E402
import icons_p06m8  # noqa: E402
import icons_p07m1  # noqa: E402
import icons_p07m2  # noqa: E402
import icons_p07m3  # noqa: E402
import icons_p07m4  # noqa: E402
import icons_p07m5  # noqa: E402
import icons_p08m2  # noqa: E402
import icons_p08m3  # noqa: E402
import icons_p08m4  # noqa: E402
import icons_rank0  # noqa: E402
import kit  # noqa: E402
import kit_m2  # noqa: E402
import kit_m3  # noqa: E402
import kit_m3c  # noqa: E402
import kit_m4b  # noqa: E402
import kit_m4c  # noqa: E402
import kit_m4d  # noqa: E402
import kit_m5  # noqa: E402
import kit_m5b  # noqa: E402
import kit_m5c  # noqa: E402
import kit_m5d  # noqa: E402
import kit_p06m4  # noqa: E402
import kit_p08m2  # noqa: E402
import kit_p11  # noqa: E402
import kit_marks  # noqa: E402

PPU = 32

# Suggested background tints for UiConfig (multiplied over slot_back's greys).
RARITY_COLORS = {
    "common": [150, 138, 126],
    "uncommon": [104, 160, 86],
    "rare": [84, 136, 214],
    "epic": [164, 96, 210],
    "legendary": [232, 150, 60],
}
# Skills by role (Yura, 2026-12-10): attack targets an enemy, buff the caster or the group, support an ally.
SKILL_ROLE_COLORS = {"attack": [206, 72, 60], "buff": [226, 174, 64], "support": [92, 172, 104], "passive": [118, 134, 166]}
# A skill's role comes from its target and passive flag (design, interface): Enemy, EnemiesAround or EnemiesInCone -> attack,
# Self or Group -> buff, Ally -> support, IsPassive -> passive. From the skill assets: slash (Enemy), battle_cry (Group),
# second_wind (Self, heals the caster), whirlwind (Enemy), toughness and pack_mule (passive).
SKILL_ROLES = {"slash": "attack", "battle_cry": "buff", "second_wind": "buff", "whirlwind": "attack",
               "toughness": "passive", "pack_mule": "passive", "dual_wield": "passive",
               "berserker_stance": "buff", "guard_stance": "buff",
               "power_shot": "attack", "arcane_arrow": "attack", "eagle_eye": "passive",
               "double_strike": "attack", "second_spin": "passive", "bursting_shot": "passive", "fireball": "attack",
               "blade_storm": "attack", "cleave": "attack", "spark": "attack",
               "taunt": "attack", "heal": "buff", "resurrection": "buff", "holy_bolt": "attack",
               "charge": "attack", "force_wave": "attack",
               "hobbling_shot": "attack", "hunters_zeal": "buff", "serrated_arrow": "attack", "rain_of_arrows": "attack",
               "light_step": "passive", "frost_arrow": "attack", "bursting_arrow": "attack", "enchanted_arrows": "buff",
               "arcane_string": "passive", "clear_mind": "passive",
               "ring_of_frost": "attack", "robe_mastery": "passive", "ignite": "passive", "two_handed_focus": "passive",
               "one_handed_focus": "passive", "ice_spikes": "buff", "meteor": "attack",
               "spear_thrust": "attack", "shield_bash": "attack", "wide_sweep": "attack", "shield_wall": "buff", "bulwark": "buff",
               "shield_mastery": "passive", "steadfast": "passive", "heavy_armor_mastery": "passive", "spear_and_shield": "passive",
               "renewal": "buff", "group_heal": "buff", "mana_transfer": "buff", "war_blessing": "buff", "guard_blessing": "buff",
               "mending_staff": "passive", "inner_peace": "passive", "rend": "attack", "parry": "passive"}
# EquipmentSlotKind -> its empty slot's silhouette (the two ring and the two earring slots share theirs).
EQUIP_SLOTS = {"MainHand": "slot_equip_main_hand", "OffHand": "slot_equip_off_hand", "Helmet": "slot_equip_helmet",
               "Armor": "slot_equip_armor", "Gloves": "slot_equip_gloves", "Boots": "slot_equip_boots",
               "Ring": "slot_equip_ring", "Earring": "slot_equip_earring", "Necklace": "slot_equip_necklace",
               "Cloak": "slot_equip_cloak"}
# The window's parts in art px (Task 3's prefabs follow them).
WINDOW = {"titleBand": {"y": 4, "h": 12, "note": "the title text is centered in it, colors.text.title"},
          "content": {"inset": 7, "top": 25, "note": "content rect from the window's top left: x 7, y 25, to 7 px from "
                                                       "the right and the bottom"},
          "close": {"right": 29, "y": 4, "size": 11, "note": "the close button's top left is at (w - 29, 4)"},
          "tabs": {"h": 16, "overlap": 1, "pitch": "tab width + 0", "note": "tabs stand on a panel's top edge; "
                   "tab_active overlaps the panel by 1 px so it joins it, tab sits 1 px higher than its foot"},
          "tooltip": {"padding": 6, "maxWidth": 160},
          "scroll": {"trackW": 12, "thumbW": 8, "thumbX": 2, "thumbInsetY": 2}}
# Yura, 2026-12-10: the stack count and the hotkey digit differ: counts (and the page number, HP and mana values) are
# bright, the hotkey digit is a muted grey-beige so it reads as a label, not a number of things.
TEXT_COLORS = {"text": [222, 208, 178], "title": [236, 222, 190], "disabled": [120, 114, 104], "shadow": [9, 7, 20],
               "digits": [236, 228, 210], "hotkey": [146, 138, 124], "warning": [234, 108, 76],
               "success": [150, 226, 110]}

# The bottom bar's layout in art px (the preview composes it from these; Task 3's prefab follows them).
# The wings tuck under the center: each wing's inner OVERLAP px lie under the center, which is drawn on top, so the
# wing's inner corner brackets (13 px arms) are hidden and its top and bottom frame runs pass under the center's
# side frame. bar_tuck_shadow sits on each wing against the center's edge.
BAR = {'center': {'w': 406,
            'h': 78,
            'note': 'bottom_bar Sliced; holds the vitals row, the experience row and the slot row; drawn over both '
                    'wings'},
 'vitals': {'y': 7,
            'h': 12,
            'hp': {'x': 21, 'w': 187},
            'mana': {'x': 212, 'w': 187},
            'fillInset': 2,
            'note': 'bar_back Sliced with bar_health / bar_mana inside (2 px inset, 8 px tall); value text centered'},
 'xp': {'x': 21,
        'y': 21,
        'w': 378,
        'h': 12,
        'note': 'bar_back Sliced with bar_xp inside (2 px inset, 8 px tall); the level at the left inside, the value '
                'text centered'},
 'pageSwitcher': {'x': 7, 'y': 35, 'w': 11, 'up': {'y': 35}, 'number': {'y': 46, 'h': 14}, 'down': {'y': 60}},
 'layoutLock': {'x': 7,
                'y': 7,
                'w': 11,
                'h': 12,
                'locked': ['lock_closed', 'lock_closed_hover', 'lock_closed_pressed'],
                'unlocked': ['lock_open', 'lock_open_hover', 'lock_open_pressed'],
                'note': 'a toggle: shows lock_closed* while the layout is locked, lock_open* while editable; Button '
                        "sprite swap (normal, hover, pressed); x and y from the center's top left"},
 'slots': {'x': 21,
           'y': 35,
           'count': 10,
           'pitch': 38,
           'size': 36,
           'hotkeys': '1..9, 0 at the bottom right',
           'pages': 3},
 'leftWing': {'w': 125,
              'h': 50,
              'y': 28,
              'overlap': 14,
              'buttons': ['inventory', 'stats', 'skills'],
              'buttonX': 7,
              'buttonY': 9,
              'buttonSize': 32,
              'buttonPitch': 34,
              'note': 'bottom_bar Sliced, drawn under the center; its inner 14 px (x 111..124) lie under the center; '
                      "y is from the center's top; buttonX and buttonY from the wing's top left"},
 'rightWing': {'w': 57,
               'h': 50,
               'y': 28,
               'overlap': 14,
               'buttons': ['auto'],
               'buttonX': 18,
               'buttonY': 9,
               'note': 'bottom_bar Sliced, drawn under the center; its inner 14 px (x 0..13) lie under the center; '
                       'the auto switch is button_square with icon_auto in both states (Yura, 2026-12-10); on adds '
                       'the button_auto_anim light, off is the glyph alone'},
 'tuckShadow': {'w': 3,
                'sprites': ['bar_tuck_shadow_left', 'bar_tuck_shadow_right'],
                'note': "on each wing, over its frame and buttons, under the center; touching the center's edge; "
                        'full wing height (stretched)'},
 'drawOrder': ['leftWing, rightWing',
               'wing buttons',
               'tuck shadows',
               'center',
               'vitals, experience, layout lock, page switcher, slots'],
 'totalWidth': 560}

# Plan 05 M2 (Task 8b): the group panel along the left edge and the groups window, in art px. The prefabs follow them.
GROUP_PANEL = {'x': 4,
 'y': 4,
 'w': 128,
 'note': "from the screen's top left; down to the bottom bar's top minus 4; scrolls when the groups don't fit "
         '(scroll_track at the right, inside)',
 'header': {'h': 34,
            'buttons': ['hub', 'groups'],
            'buttonX': 0,
            'buttonY': 0,
            'buttonPitch': 34,
            'gold': {'icon': {'x': 68, 'y': 12, 'sprite': 'icon_gold'},
                     'text': {'x': 79, 'y': 10, 'w': 49, 'h': 12, 'align': 'right', 'color': 'digits'},
                     'note': "the player's gold (Yura, 2026-12-12: only here, not in the inventory): the coin right "
                             "of the two buttons, the amount right-aligned to the panel's right edge; 49 px fit "
                             "'99,999,999' (digits 5 px, the comma 4 px at 10 pt); from 100,000,000 the amount is "
                             "written in millions with 'M' ('123,456M'); the tooltip 'Gold' gives the full amount"},
            'note': "button_hub and button_groups side by side at the panel's top, the gold right of them"},
 'entry': {'sprite': 'group_entry',
           'watched': 'group_entry_watched',
           'padding': 5,
           'paddingBottom': 3,
           'gap': 3,
           'title': {'h': 26,
                     'name': {'y': -2, 'h': 12, 'right': 27},
                     'place': {'y': 12, 'h': 12, 'right': 18},
                     'note': 'two lines: the name, with the two small buttons at its right; below it the place '
                             '(colors.text.text) and, in combat, icon_combat 16x16 at the right end, its bottom on '
                             "the title's; both texts end with an ellipsis when too long"},
           'member': {'h': 24,
                      'gap': 2,
                      'classIcon': {'x': 0, 'y': 4, 'size': 16, 'note': 'Icons/Classes/<class>.png'},
                      'crown': {'x': 18,
                                'y': 1,
                                'sprite': 'icon_crown',
                                'note': 'the leader only; the name moves right by 13'},
                      'name': {'x': 18,
                               'y': -1,
                               'h': 12,
                               'note': 'colors.text.text; icon_dead 16x16 at the right end for a dead member'},
                      'health': {'x': 18,
                                 'y': 12,
                                 'h': 5,
                                 'track': 'bar_back_small',
                                 'fill': 'bar_health_small',
                                 'fillInset': 1},
                      'mana': {'x': 18,
                               'y': 18,
                               'h': 5,
                               'track': 'bar_back_small',
                               'fill': 'bar_mana_small',
                               'fillInset': 1},
                      'effects': {'x': "the panel's right edge + 2",
                                  'y': 6,
                                  'size': 12,
                                  'pitch': 13,
                                  'frames': ['effect_frame_buff', 'effect_frame_debuff'],
                                  'icon': 'Icons/Effects/<key>.png at (1, 1)',
                                  'note': "outside the panel, over the map; a row per member; hidden by the group's "
                                          'toggle; each from the back: an opaque dark 10x10 at (1, 1), the icon, the '
                                          "frame's ring over both"}},
           'buttons': {'gear': 'button_small_gear',
                       'effects': ['button_small_effects', 'button_small_effects_off'],
                       'size': 12,
                       'y': -2,
                       'note': "on the entry's title row, right end, gear rightmost, the effects toggle 1 left of "
                               'it'}}}
GROUPS_WINDOW = {'w': 432,
 'h': 300,
 'note': 'a global window (sprite window), centered; content rect as window.content',
 'tiles': {'y': 0,
           'h': 44,
           'w': 80,
           'gap': 4,
           'sprite': 'tile',
           'first': 'Pool (text)',
           'last': '+ (icon_add)',
           'scrollBar': {'y': 46, 'h': 12, 'right': 96},
           'note': "the Pool and the + stand at the ends of the row; the groups' tiles scroll sideways between them, "
                   "the scroll bar (scroll_track, scroll_thumb) under them when they don't fit, left of the Active "
                   'line; a group tile: name, place (colors.text.disabled), member count, icon_combat or icon_dead'},
 'active': {'y': 46, 'w': 92, 'h': 16, 'note': 'Active: N / limit, right aligned, colors.text.digits'},
 'body': {'y': 64,
          'sprite': 'panel',
          'note': "the current view: the pool, the create view, a group's settings or the location list"},
 'row': {'h': 18,
         'sprite': 'row',
         'columns': 2,
         'gap': 2,
         'note': "name, then 'Level N, <class>', each cut with an ellipsis and whole in the row's tooltip; "
                 'in the member list also bar_back_small + bar_health_small (60 px) and '
                 'icon_dead'},
 'settings': {'name': 'text_field (h 16)',
              'modes': ['mode_focus', 'mode_defend', 'mode_spread'],
              'modePitch': 34,
              'buttons': ['Send', 'Recall', 'Rejoin', 'Disband'],
              'buttonH': 16,
              'dropLine': 'drop_line'},
 'locations': {'buttonH': 16,
               'keyButtonH': 32,
               'gap': 4,
               'note': "a boss location's button is keyButtonH high: its name in the upper half, its key and how many there "
                       'are in the lower, both colors.text.text, colors.text.disabled while it is off'}}


# Plan 05 M3 (Task 11): the character windows, in art px. Every window is a character window on the window sprite; its
# x and y below are in its content rect (window.content: from (7, 25) of the window to 7 px from the right and the
# bottom); its title is "<Kind>: <name>", ending with an ellipsis when too long. Each fits a 960x540 canvas with room.
INVENTORY = {'w': 424,
 'h': 266,
 'coords': 'x and y in the content rect (window.content), w and h of the whole window',
 'equipment': {'left': ['helmet', 'armor', 'gloves', 'boots'],
               'right': ['earring', 'earring', 'necklace', 'cloak'],
               'bottom': ['ring', 'main_hand', None, 'off_hand', 'ring'],
               'note': 'kept from Task 2: the left column top to bottom, the right column, the bottom row left to '
                       'right; null is the place under the character, left empty'},
 'doll': {'x': 0,
          'y': 0,
          'w': 196,
          'h': 198,
          'sprite': 'panel',
          'slotInset': 4,
          'pitch': 38,
          'note': 'the equipment slots in the doll panel: the left column at x 4, the right column at x 156, rows '
                  'from y 4 every 38; the bottom row at y 156, columns from x 4 every 38'},
 'portraitBack': {'x': 42, 'y': 4, 'w': 112, 'h': 150, 'sprite': 'portrait_back',
                  'note': 'in the doll panel, between the two columns, above the bottom row'},
 'portrait': {'x': 49,
              'y': 28,
              'w': 82,
              'h': 116,
              'scale': 1,
              'note': "in the doll panel: the unit frame's top left (82x116, 128 to a world unit, pivot at "
                      "the feet: the frame's bottom edge, y 144), so the feet stand on portrait_back's floor band; "
                      "facing right, idle"},
 'bag': {'columns': 5,
         'x': 200,
         'y': 0,
         'w': 210,
         'h': 198,
         'sprite': 'panel',
         'slotInset': 4,
         'pitch': 38,
         'visibleRows': 5,
         'scrollBar': {'x': 194, 'y': 4, 'w': 12, 'h': 190},
         'note': "slots from (4, 4) in the bag panel, as many as the character's inventory has (the config's slot "
                 "count plus its passives' bonus), in rows of columns; past visibleRows the bag scrolls by whole rows "
                 "(scroll_track, scroll_thumb); the track's place is kept when nothing scrolls, so the layout doesn't "
                 "jump; an enhanced item's slot shows +N at its bottom left (colors.text.digits, Yura 2026-12-12; the "
                 "padlock stands top right) (enhanceable items don't stack, so a count never shows with it)"},
 'unload': {'x': 378, 'y': 202, 'size': 32,
            'sprites': ['button_unload', 'button_unload_hover', 'button_unload_pressed', 'button_unload_disabled'],
            'note': "under the bag's right end; always enabled (unloading works from anywhere, a dead character's "
                    "too); its tooltip 'Unload to the stash; locked slots stay'"},
 'itemCard': {'sprite': 'tooltip',
              'padding': 6,
              'maxWidth': 160,
              'lock': {'right': 6, 'y': 5, 'locked': ['lock_closed', 'lock_closed_hover', 'lock_closed_pressed'],
                       'unlocked': ['lock_open', 'lock_open_hover', 'lock_open_pressed']},
              'note': "a left click's card beside its slot (right of it, or left when that is off screen), wholly on "
                      "screen: the item tooltip's text, and for a bag slot the padlock at its top right (M1's bar "
                      "lock button, its own raycast target); the name line leaves 14 px for it"}}
SKILLS = {'w': 380,
 'h': 386,
 'coords': 'x and y in the content rect (window.content), w and h of the whole window',
 'list': {'x': 0, 'y': 0, 'w': 366, 'h': 354, 'sprite': 'panel', 'inset': 4, 'visibleRows': 6,
          'scrollBar': {'x': 350, 'y': 4, 'w': 12, 'h': 346},
          'note': "rows from (4, 4), scrolling by whole rows past visibleRows; the track kept as in the bag; the "
                  "class's skills but its basic attack (decision 11)"},
 'row': {'w': 342,
         'h': 56,
         'gap': 2,
         'sprites': ['skill_row', 'skill_row_hover'],
         'slot': {'x': 4, 'y': 10, 'note': "the skill's slot (vertically centered): slot_back tinted by its role, the "
                                          "icon, slot"},
         'name': {'x': 44, 'y': 4, 'h': 12, 'color': 'title'},
         'description': {'x': 44, 'y': 16, 'lines': 2, 'lineH': 12, 'right': 4, 'color': 'text',
                         'note': 'wrapped to two lines, the second ending with an ellipsis when it is longer'},
         'needs': {'x': 44, 'y': 40, 'h': 12, 'gap': 8, 'color': 'disabled',
                   'note': "a learnable skill's needs, in this order, gap px apart: 'Level N'; the gold as icon_gold "
                           "(at y +2) and the amount; the book as its name and the character's count of it ('Rare "
                           "spellbook 0/1'), in the hub with the stash's after it ('Rare spellbook 0/1, stash 2'); a part "
                           "not met in colors.text.warning; it ends 4 px before the Learn button, and when too long "
                           "the book's name is cut with an ellipsis (the row's tooltip lists every need in full)"},
         'state': {'right': 4, 'y': 4, 'h': 12,
                   'note': "a known skill: 'Known' (a passive 'Passive') right aligned on the name's line, "
                           "colors.text.disabled; the name ends before it"},
         'learn': {'right': 4, 'y': 36, 'w': 44, 'h': 16,
                   'note': 'a learnable skill: the Learn text button (button*) at the bottom right, on the needs line, '
                           'disabled until all is met'}}}
STATS = {'w': 260,
 'h': 440,
 'coords': 'x and y in the content rect (window.content), w and h of the whole window',
 'note': "442 at most: between the top bar and the bottom bar on the smallest canvas (960x540); so the experience and "
         "the health, and the heal and mana sliders, share a line, in the base stats' columns; 8 px of room "
         "under the check boxes",
 'level': {'x': 0, 'y': 0, 'h': 12, 'note': "'Level N' left (colors.text.title), the class's name right"},
 'xp': {'x': 0, 'y': 14, 'w': 117, 'h': 12, 'name': {'x': 6, 'text': 'XP'},
        'note': "bar_back with bar_xp inside (2 px inset), its name at the left inside, the value centered ('45/600')"},
 'health': {'x': 129, 'y': 14, 'w': 117, 'h': 12, 'note': 'bar_back with bar_health inside, the value centered'},
 'list': {'x': 0, 'y': 30, 'w': 246, 'h': 294, 'sprite': 'panel', 'inset': 6, 'lineH': 12,
          'baseStats': {'columns': 2, 'rows': 3, 'w': 111, 'gap': 12, 'h': 36,
                        'note': "the six base stats above the others, down the left column and then the right: Strength, "
                                "Dexterity, Vitality; Intelligence, Wisdom, Willpower"},
          'groupGap': 6,
          'note': "one line per UiConfig.StatLines entry but those for tooltips only: the name left (colors.text.text), "
                  "the value right (colors.text.digits); groupGap above each line that starts a group "
                  "(StatLine.StartsGroup); the base stats, 18 stats and 5 gaps fill it; the stat's description is its "
                  "tooltip"},
 'sliders': {'y': [328, 358],
             'columns': [{'x': 0, 'w': 117}, {'x': 129, 'w': 117}],
             'label': {'h': 12, 'note': "the name left, the value right (colors.text.digits): 'Heal at' 40%, "
                                        "'Mana restore at' 30%, 'Search distance' 6.0"},
             'slider': {'dy': 14, 'h': 12, 'w': 246,
                        'track': {'y': 2, 'h': 8, 'sprite': 'slider_track'},
                        'fill': {'inset': 2, 'h': 4, 'sprite': 'slider_fill', 'note': 'always 4 px tall: Sliced '
                                 'only along its width'},
                        'thumb': {'w': 7, 'h': 12,
                                  'sprites': ['slider_thumb', 'slider_thumb_hover', 'slider_thumb_pressed',
                                              'slider_thumb_disabled']}},
             'note': 'the heal threshold and the mana threshold in the two columns, then the search distance over the whole '
                     'width; each a label row and, 14 below it, the slider'},
 'autoAttack': {'x': 0, 'y': 388, 'w': 117, 'h': 12, 'box': 12, 'label': {'x': 18},
                'sprites': ['checkbox', 'checkbox_hover', 'checkbox_disabled',
                            'checkbox_on', 'checkbox_on_hover', 'checkbox_on_disabled'],
                'note': 'a check box under the sliders, in the left column: the box and, 18 right of it, its '
                        'label; checked while the character uses its basic attack without an attack order, on autobattle '
                        'and under manual control'},
 'autoLoot': {'x': 129, 'y': 388, 'w': 117,
              'note': 'a check box like autoAttack, in the right column; checked while the character walks to loot on '
                      'autobattle'}}
ENHANCEMENT = {'w': 260,
 'h': 282,
 'coords': 'x and y in the content rect (window.content), w and h of the whole window',
 'places': {'y': 0,
            'item': {'x': 56, 'empty': 'slot_item_place'},
            'scroll': {'x': 154, 'empty': 'slot_scroll_place'},
            'label': {'dy': 38, 'h': 12, 'note': "'Item' and 'Scroll' centered under the places"},
            'note': "two slots (slot_back untinted while empty, the silhouette, slot); a '+' between them"},
 'info': {'x': 0, 'y': 52, 'w': 246, 'h': 108, 'sprite': 'panel', 'inset': 6, 'lineH': 12, 'bonusLines': 3,
          'note': "lines from the top: the item's name with +N in its rarity's color; 'Chance' and the percent right "
                  "aligned; one line per enhancement modifier, 'Attack +9', enhance_arrow, '+10' right aligned (up to "
                  "bonusLines; an item with more grows the panel and the window by lineH each); 'Enhancement N/max'; "
                  "the failure line ('If it fails, the item breaks; its crystals go to the stash.' in colors.text."
                  "warning while a normal scroll is chosen below 100%, else 'If it fails, the item stays.'), wrapped to two lines. Empty "
                  "item place: 'Put an item here.' (colors.text.disabled)"},
 'scrolls': {'y': 164,
             'label': {'h': 12, 'text': 'Scrolls'},
             'row': {'dy': 14, 'pitch': 38, 'max': 6, 'selected': 'slot_selected',
                     'note': "one slot per bag slot holding a fitting scroll (normal or stable), with its count; the "
                             "chosen one with slot_selected over the frame; past max the row scrolls sideways (a "
                             "horizontal scroll bar under it, rare: a bag rarely holds over 6 such stacks)"}},
 'result': {'y': 218, 'h': 14, 'icon': {'x': 0, 'y': 1},
            'text': {'x': 16},
            'sprites': ['result_success', 'result_broken', 'result_kept'],
            'note': "the last attempt: 'Enhanced to +4.' (colors.text.success), 'The item broke.' (colors.text."
                    "warning), 'Failed; the item stays.' (colors.text.text); also the window's refusal line (why a "
                    "drop or the item can't be taken), colors.text.warning without an icon, until the next result or "
                    "refusal"},
 'enhance': {'y': 234, 'w': 64, 'h': 16, 'note': 'the Enhance text button, centered'}}
CONFIRM = {'w': 252,
 'h': 92,
 'coords': 'x and y in the content rect (window.content), w and h of the whole window',
 'sprite': 'window',
 'question': {'y': 4, 'lineH': 12, 'lines': 3, 'note': "centered, wrapped; the title band names the action; the Dismiss question's longest name and its second line set the width"},
 'buttons': {'labels': ['Yes', 'No'], 'w': 48, 'h': 16, 'gap': 8, 'bottom': 0, 'note': 'centered at the bottom'},
 'shade': 'colors.modalShade over the whole screen, under the dialog: the raycast blocker',
 'note': 'the shared modal dialog: centered, no close button, not movable'}


def sprite(name, size, border=None, note="", pivot=(0.5, 0.5)):
    entry = {"name": name, "file": f"UI/{name}.png", "size": list(size), "pivot": list(pivot),
             "border": border or {"left": 0, "bottom": 0, "right": 0, "top": 0},
             "imageType": "Sliced" if border else "Simple"}
    if note:
        entry["note"] = note
    return entry


# Plan 05 M3c (Task 14g, Yura 2026-12-12): the gold moves to the top bar (variant c, picked by Yura: a strip at the top
# center); the skills window gets the tabs Active, Passive and Learn, a grid of known skills by category, and grows by
# the tabs' height so Learn keeps its 6 rows.
del GROUP_PANEL["header"]["gold"]
GROUP_PANEL["header"]["note"] = "button_hub, button_groups, button_quests and button_wiki side by side at the panel's top, one every buttonPitch; the fourth's right edge passes the panel's 128 by 6 px, over the map"
GROUP_PANEL["header"]["buttons"] = ["hub", "groups", "quests", "wiki"]

kit_marks.add_to(GROUP_PANEL["entry"]["member"])
GROUP_PANEL["header"]["mark"] = {"button": "quests", "x": 23, "y": -2, "sprite": "quest_ready", "note": "over button_quests' top right while any taken quest is ready to claim (decision 39)"}
TOP_BAR = {"anchor": "top center", "x": 0, "y": 0, "w": 132, "h": 20, "sprite": "top_bar",
           "gold": {"icon": {"x": 8, "y": 6, "sprite": "icon_gold"},
                    "text": {"x": 19, "y": 4, "w": 49, "h": 12, "align": "right", "color": "digits"},
                    "note": "the player's gold, grouped up to 99,999,999, from 100,000,000 in whole millions with 'M'; "
                            "tooltip 'Gold' with the full amount, hanging below the bar"},
           "characters": {"icon": {"x": 80, "y": 6, "sprite": "icon_characters"},
                          "text": {"x": 91, "y": 4, "w": 33, "h": 12, "align": "left", "color": "digits"},
                          "note": "active/limit ('3/4'), colors.text.warning when the limit is reached; tooltip "
                                  "'Characters', 'In groups: N of M.', below the bar"},
           "note": "centered at the screen's top, under every window, a raycast target; x is the offset from the "
                   "center (0); room for more blocks later (the strip grows, staying centered)"}
SKILLS["h"] = 401
SKILLS["list"]["y"] = 15
SKILLS["list"]["note"] = ("the active tab's body, under the tabs: the Learn tab's rows from (4, 4), scrolling by whole "
                          "rows past visibleRows; the Active and Passive tabs' grid (skills.grid) in the same panel")
SKILLS["tabs"] = {"x": 0, "y": 0, "w": 72, "h": 16, "labels": ["Active", "Passive", "Learn"],
                  "sprites": ["tab", "tab_hover", "tab_active"],
                  "note": "side by side from the content's left (pitch = w); the label centered, colors.text.title on "
                          "the active tab (1 px higher), colors.text.text on the others; the active one overlaps the "
                          "list's panel by 1 px (window.tabs)"}
SKILLS["grid"] = {"inset": 4, "pitch": 38, "columns": 8,
                  "header": {"h": 38, "name": {"x": 2, "y": 16, "h": 12, "color": "title"},
                             "line": {"x": 2, "y": 31, "h": 2, "right": 18, "sprite": "category_line"}},
                  "categories": {"active": ["Physical", "Magic", "Buffs", "Debuffs", "Toggles", "Other"],
                                 "passive": ["Class", "Weapon", "Items", "Other"]},
                  "note": "known skills only: per category with a known skill, a header row (one pitch tall, so the "
                          "list scrolls by whole 38 px units) then its slots, 8 a row from x inset; slots as the bar's "
                          "(slot_back tinted by role, icon, slot frame); 'Nothing left to learn.' on an empty Learn tab"}


# Plan 05 M4b (Task 17b): the stash window (decision 11) and the shop window (decision 13), global windows on the window
# sprite opened by the village's storehouse and shop; x and y in the content rect as in the character windows. Only
# icon_search is new (kit_m4b); everything else is the kit's. At the smallest canvas (960x540) the stash window stands
# right of the group panel with an inventory window right of it: 4 + 128 + 4 + 376 + 4 + 424 = 940 <= 960; its height
# (24 + 411 = 435) stays above the bottom bar's top (540 - 78 = 462).
STASH_COLUMNS, STASH_ROWS = 9, 9
SEARCH = {"sprites": ["text_field", "text_field_focus"],
          "icon": {"x": 4, "y": 3, "sprite": "icon_search"},
          "text": {"x": 15, "y": 0, "right": 4, "h": 12, "color": "text"},
          "placeholder": {"text": "Search", "color": "disabled"},
          "note": "a plain TMP input field (as the group name field: navigation None, so the game's keys are off while "
                  "it has the focus); text_field_focus while focused; the magnifier at the left in both states; the "
                  "placeholder shows only while the field is empty and not focused; the text ends with no ellipsis "
                  "(it scrolls inside the field, TMP's default)"}
STASH = {"w": 38 * STASH_COLUMNS + 34,
         "h": 38 * STASH_ROWS + 69,
         "columns": STASH_COLUMNS,
         "rows": STASH_ROWS,
         "coords": "x and y in the content rect (window.content), w and h of the whole window",
         "size": "w = 38 * columns + 34, h = 38 * rows + 69 (UiConfig.StashColumns and StashRows take columns and rows)",
         "title": "Stash",
         "firstPlace": {"anchor": "top left", "x": 136, "y": 24,
                        "note": "on the canvas, right of the group panel (groupPanel.x + w + 4) and under the top bar "
                                "(topBar.h + 4), so the gold and the panel stay visible and an inventory window (424 "
                                "wide) fits right of it at x 516 (to 940) on a 960x540 canvas; the bottom at y 435, "
                                "above the bottom bar (its top at 462); at x 136 the stash covers the group panel's effect icons "
                                "(drawn from the panel's right edge + 2, x 134 onward), accepted because hub "
                                "characters rarely carry effects and the window moves"},
         "sort": {"x": 0, "y": 0, "w": 54, "h": 16, "labels": ["Kind", "Rank", "Rarity", "Name"],
                  "sprites": ["tab", "tab_hover", "tab_active"],
                  "note": "the sort buttons as the skills window's tabs (skills.tabs): side by side from the content's "
                          "left (pitch = w), standing on the grid panel's top edge, the chosen one tab_active (title "
                          "color, 1 px higher, joins the panel), Kind at first; the tooltip names the order ('Sort by "
                          "rarity, then kind, rank and name')"},
         "search": dict(SEARCH, x=224, y=0, w=138, h=14),
         "grid": {"x": 0, "y": 15, "w": 38 * STASH_COLUMNS + 20, "h": 38 * STASH_ROWS + 8, "sprite": "panel",
                  "slotInset": 4, "pitch": 38, "slot": 36,
                  "scrollBar": {"x": 38 * STASH_COLUMNS + 4, "y": 4, "w": 12, "h": 38 * STASH_ROWS},
                  "note": "the stash's filled slots in the window's order, columns a row from (4, 4) every pitch, rows "
                          "shown at once, scrolled by whole rows (scroll_track, scroll_thumb; the track's place kept "
                          "when nothing scrolls, as the bag's); slots as the bag's (slot_back tinted by rarity, the "
                          "icon, the frame, slot_lock on a locked item, the count top left, +N bottom left); the whole "
                          "panel is the drop target for an item from an inventory window; empty: 'The stash is empty.' "
                          "or, while a search is on, 'Nothing found.' at (4, 4), colors.text.disabled"},
         "count": {"x": 8, "y": 38 * STASH_ROWS + 25, "h": 12, "align": "left", "color": "text",
                   "note": "under the grid: '340/1000', the stacks of the cap; '12 of 340' while a search is on"},
         "message": {"right": 8, "y": 38 * STASH_ROWS + 25, "h": 12, "align": "right", "color": "warning",
                     "note": "the window's line, right aligned on the count's row: 'Select a character in the village' "
                             "after a Shift+click with no character in the hub selected; the count's text ends before it"},
         "enhancement": {"block": "enhancement", "title": "Enhance: Stash",
                         "note": "the stash's enhancement window is the enhancement block unchanged (260x282); it opens "
                                 "beside the stash window, tops in line: right of it at (512, 24) on a 960x540 canvas, "
                                 "over the inventory window's left part when one stands there (the three don't fit side "
                                 "by side at 960: 132 + 376 + 260 + 424 > 960); the scroll row lists the stash's "
                                 "fitting scrolls"}}
# Plan 05 M4c (Task 19a, decisions 14 to 18): the shop on lists, as a store (Yura 2026-12-13, Lineage 2's Store window's
# mechanics, never its look). Each tab is a left grid of slots, list_arrow, and a right grid of slots, the tab's list;
# under them the gold and the list's total; at the bottom the window's line, then Into (Buy only), the confirm button
# and Reset. Only list_arrow is new (kit_m4c); the rest is the kit's. The window is 446x393 (content 432x361); centered
# on a 960x540 canvas it stands at x 257..703, clear of the group panel (to x 132), and the bottom bar's clearance lifts
# it from y 73..466 to y 69..462, under the top bar (to y 20) and on the bottom bar's top (462).
# Plan 05 M4d (Task 19d, decisions 19 to 23): the category filter, a row of eight small icon tabs (kit_m4d's filter_tab
# frames with a filter_* glyph) on its own row right under the shop's tabs, where v13's search row stood, left aligned
# over the left grid, on Buy and Sell; the chosen category's name right of it. The search row (the search field, on Buy
# and Sell since decision 24, Yura 2026-12-14, 00:41: "let Buy have search too", and the count) moves under the filter
# row (v2, Yura 2026-12-13, 23:38: "reduce the distance from the tabs to the filters"), and everything under them
# moves down by the row's 24 px (a 22 px tab and a 2 px gap): the window is 446x417 (content 432x385); centered on a
# 960x540 canvas it would stand at y 61..478, and the bottom bar's clearance lifts it to y 45..462, under the top bar
# (to y 20) and on the bottom bar's top (462).
# Plan 05 M4e (Task 19g, decisions 25 to 31): the shop's long list (Yura 2026-12-14, 02:12: "a list of up to 100 lines
# with a scroll bar on all tabs (needs art, the window a bit wider)"). The list gets the left grid's scroll bar (the
# kit's scroll_track and scroll_thumb, 12 px, 2 px right of its last column, the same 4 px inset), so its rect grows
# from 158 to 172 px; everything right of the arrow lane moves with it: the content 432 -> 446, the window 446 -> 460
# (height 417 kept); the list's x stays 274, so the arrow lane and the filter's label don't move. No new sprite.
# Centered on a 960x540 canvas the window stands at x 250..710 (clear of the group panel, to x 132), y 45..462.
SHOP_GRID_COLUMNS, SHOP_GRID_ROWS = 6, 7
SHOP_LIST_COLUMNS, SHOP_LIST_ROWS = 4, 7
SHOP_PITCH, SHOP_SLOT, SHOP_INSET = 38, 36, 4
SHOP_GRID_W = SHOP_PITCH * SHOP_GRID_COLUMNS + 20             # 248: slots, the scroll bar (12) and the insets, as stash.grid
SHOP_LIST_W = SHOP_PITCH * SHOP_LIST_COLUMNS + 20            # 172: slots, the scroll bar (12) and the insets, as SHOP_GRID_W
SHOP_GRID_SPAN = SHOP_PITCH * SHOP_GRID_COLUMNS + 12          # 240: the left grid's slots and scroll bar (x 4..244)
SHOP_GRIDS_H = SHOP_PITCH * SHOP_GRID_ROWS + 8                # 274: both grids
SHOP_CONTENT_W = 446                                          # 248 + 26 (the arrow's lane) + 172
SHOP_BODY_Y = 15
SHOP_FILTER_TAB, SHOP_FILTER_PITCH = 22, 24                   # the filter tab's side; its pitch (a 2 px gap)
SHOP_FILTER_Y = SHOP_BODY_Y + 4                               # 19: right under the tabs, where v13's search row stood
SHOP_SEARCH_Y = SHOP_FILTER_Y + SHOP_FILTER_TAB + 2           # 43: 2 px under the filter row (19 in v13)
SHOP_GRIDS_Y = SHOP_SEARCH_Y + 14                             # 57: the search row's end, as in v13 (33 there)
SHOP_FIELDS_Y = SHOP_GRIDS_Y + SHOP_GRIDS_H + 4               # 335
SHOP_MESSAGE_Y = SHOP_FIELDS_Y + 14 + 4                       # 353
SHOP_BUTTONS_Y = SHOP_MESSAGE_Y + 12 + 4                      # 369
SHOP_LIST_X = SHOP_CONTENT_W - SHOP_LIST_W                    # 274
SHOP_BUTTON_W, SHOP_GAP = 64, 4
SHOP_RESET_X = SHOP_CONTENT_W - SHOP_BUTTON_W                 # 382
SHOP_CONFIRM_X = SHOP_RESET_X - SHOP_GAP - SHOP_BUTTON_W      # 314
SHOP_INTO_W = 236                                             # 7 + "Into: " (28) + 24 letters at the font's widest (8) + 7 = 234, +2
SHOP_INTO_X = SHOP_CONFIRM_X - SHOP_GAP - SHOP_INTO_W         # 74
SHOP_ARROW_X = (SHOP_INSET + SHOP_GRID_SPAN + SHOP_LIST_X + SHOP_INSET - 16) // 2   # 253: centered in the lane 244..278
# The filter row's categories in ItemCategories.Row's order (decision 19): the one place their names live (decision 20).
SHOP_FILTER_CATEGORIES = [("All", "filter_all"), ("Weapons", "filter_weapons"), ("Armor", "filter_armor"),
                          ("Jewelry", "filter_jewelry"), ("Consumables", "filter_consumables"),
                          ("Scrolls, books", "filter_scrolls"), ("Materials", "filter_materials"),
                          ("Other", "filter_other")]
SHOP_FILTER_END = SHOP_INSET + SHOP_FILTER_PITCH * (len(SHOP_FILTER_CATEGORIES) - 1) + SHOP_FILTER_TAB   # 194
SHOP_LABEL_X = SHOP_FILTER_END + 4                            # 198
SHOP_LABEL_W = SHOP_LIST_X - 4 - SHOP_LABEL_X                 # 72: to 4 px short of the list's column (x 274)


def shop_field(x, w, label, note):
    """A sunken read-only field (text_field) under a grid: its label at the left, the amount right aligned, icon_gold
    after it; x and y of the parts in the field, all measured from the field's left and top (icon.x is the coin's left
    edge, 13 px short of the field's right edge)."""
    return {"x": x, "y": SHOP_FIELDS_Y, "w": w, "h": 14, "sprite": "text_field",
            "label": {"x": 5, "y": 1, "h": 12, "text": label, "color": "text"},
            "amount": {"right": 16, "y": 1, "w": 64, "h": 12, "align": "right", "color": "digits",
                       "widest": "99,999,999",
                       "format": "the top bar's: grouped with commas below 100,000,000, whole millions with 'M' from "
                                 "there"},
            "icon": {"x": w - 13, "y": 3, "sprite": "icon_gold"},
            "note": note}


SHOP = {"w": SHOP_CONTENT_W + 14,
        "h": 25 + SHOP_BUTTONS_Y + 16 + 7,
        "coords": "x and y in the content rect (window.content), w and h of the whole window; a grid's slots, scroll bar "
                  "and empty text in the grid's rect",
        "title": "Shop",
        "firstPlace": {"anchor": "center",
                       "note": "centered as every global window; on a 960x540 canvas at x 250..710 (clear of the group "
                               "panel, which ends at x 132) and, lifted by the bottom bar's clearance from y 61..478, "
                               "y 45..462 (under the top bar, which ends at y 20, so its gold stays visible; 417 of the "
                               "442 px between the top bar and the bottom bar's top)"},
        "tabs": {"x": 0, "y": 0, "w": 72, "h": 16, "labels": ["Buy", "Sell", "Buyback"],
                 "sprites": ["tab", "tab_hover", "tab_active"],
                 "note": "as skills.tabs: side by side from the content's left, the active one joins the body's panel; "
                         "Buy at first; each tab keeps its own list while the tabs are switched"},
        "body": {"x": 0, "y": SHOP_BODY_Y, "w": SHOP_CONTENT_W, "h": SHOP_GRIDS_Y + SHOP_GRIDS_H - SHOP_BODY_Y,
                 "sprite": "panel",
                 "note": "one recessed panel under the tabs holding the filter row, the search row, both grids and the "
                         "arrow; the grids are drawn on it (no panel of their own), so nothing moves between the tabs"},
        "search": dict(SEARCH, x=SHOP_INSET, y=SHOP_SEARCH_Y, w=SHOP_GRID_SPAN, h=14,
                       tabs=["buy", "sell"],
                       note="Buy and Sell (Sell's since M4b; Buy's too since M4d decision 24, Yura 2026-12-14, "
                            "00:41), at the same place on both, on its own row under the filter row, over the left "
                            "grid and as wide as it (its slots and scroll bar); stash.search's rules on both (the "
                            "item's name contains the text, case ignored): on Buy it searches the shop's goods, on "
                            "Sell the stash; the search and the filter both apply; each tab keeps its own text while "
                            "the window is open, both empty at each opening; hidden on Buyback, where its band stays "
                            "empty (the count stays on the row)"),
        "count": {"x": SHOP_LIST_X + SHOP_INSET, "y": SHOP_SEARCH_Y + 1, "w": SHOP_LIST_W - 2 * SHOP_INSET, "h": 12,
                  "align": "right", "color": "text", "widest": "999/999",
                  "note": "'N/M' over the list on the search's row, right aligned with the list's scroll bar's right "
                          "edge: the list's lines of its capacity; M is `UiConfig.ShopListCapacity` on Buy and Sell, "
                          "`BuybackCapacity` on Buyback (decisions 25 and 28); its widest '999/999', the largest the "
                          "config allows; 34 px clear of the search field; the count in colors.text.warning while "
                          "N = M (the list is full); it moves with the search's row, under the filter row and its "
                          "label"},
        "filter": {"x": SHOP_INSET, "y": SHOP_FILTER_Y, "w": SHOP_FILTER_TAB, "h": SHOP_FILTER_TAB,
                   "pitch": SHOP_FILTER_PITCH,
                   "categories": [{"name": n, "sprite": s} for n, s in SHOP_FILTER_CATEGORIES],
                   "sprites": ["filter_tab", "filter_tab_hover", "filter_tab_active"],
                   "glyph": {"x": 3, "y": 3, "w": 16, "h": 16, "tint": {"plain": "text", "chosen": "digits"},
                             "note": "the category's sprite on its tab at the same place in all three looks, so "
                                     "choosing never shifts it; Image.color colors.text.text on the plain and the "
                                     "hovered tab, colors.text.digits (lit) on the chosen one"},
                   "label": {"x": SHOP_LABEL_X, "y": SHOP_FILTER_Y + (SHOP_FILTER_TAB - 12) // 2, "w": SHOP_LABEL_W,
                             "h": 12, "align": "left", "color": "title", "widest": "Scrolls, books",
                             "note": "the chosen category's name in the band right of the row, vertically centered "
                                     "on the tabs; 'All' at each opening; the widest name takes 67 of its 72 px in "
                                     "the game's font, ending 4 px short of the list's column (over the empty arrow "
                                     "lane at the row's height); hidden with the row on Buyback"},
                   "tooltip": {"side": "below", "text": "the category's name alone",
                               "note": "a HoverTip with the shop's other tips' timing, hung below the hovered tab "
                                       "(TipSide.Below) and kept whole on the canvas by Tooltip; one line, so it "
                                       "covers at most the top of the first row's slots under the pointer"},
                   "tabs": ["buy", "sell"],
                   "note": "the category filter (decisions 19 to 23): the categories' tabs side by side from (x, y), "
                           "one every pitch, left aligned over the left grid on its own row right under the tabs (the "
                           "search row, the search field on Buy and Sell and the count, under it), on Buy and Sell "
                           "(each keeps its own choice while the window is open; All at each opening); hidden on "
                           "Buyback (SetActive(false)), where its band stays empty, so the grids never move between tabs; "
                           "the chosen tab filter_tab_active (ChoiceButton.Chosen, the frame recessed), the others "
                           "filter_tab and filter_tab_hover under the pointer; no disabled or waiting look (the row "
                           "stays live while a deal waits); a left click chooses, a right click does nothing, no key, "
                           "navigation None; the row's container is no raycast target (a click between two tabs "
                           "reaches nothing)"},
        "grid": {"x": 0, "y": SHOP_GRIDS_Y, "w": SHOP_GRID_W, "h": SHOP_GRIDS_H,
                 "columns": SHOP_GRID_COLUMNS, "rows": SHOP_GRID_ROWS, "pitch": SHOP_PITCH, "slot": SHOP_SLOT,
                 "slotInset": SHOP_INSET,
                 "scrollBar": {"x": SHOP_PITCH * SHOP_GRID_COLUMNS + SHOP_INSET, "y": SHOP_INSET, "w": 12,
                               "h": SHOP_PITCH * SHOP_GRID_ROWS},
                 "empty": {"x": SHOP_INSET, "y": SHOP_INSET, "w": SHOP_PITCH * SHOP_GRID_COLUMNS - 2, "h": 12,
                           "color": "disabled", "widest": "Everything is in the list.",
                           "texts": {"buy": ["Nothing for sale.", "Nothing found.", "Nothing in this category."],
                                     "sell": ["The stash is empty.", "Nothing found.", "Everything is in the list.",
                                              "Nothing in this category."],
                                     "buyback": ["Nothing sold yet.", "Everything is in the list."]}},
                 "note": "the left grid (UiConfig.ShopGridColumns and ShopGridRows take columns and rows): the tab's "
                         "items, columns a row from (slotInset, slotInset) every pitch, rows shown at once, scrolled "
                         "by whole rows through the shared SlotGrid as stash.grid (scroll_track, scroll_thumb; the "
                         "track's place kept when nothing scrolls); slots as the bag's (slot_back tinted by rarity, "
                         "the icon, the frame, the count top left, +N bottom left); Buy: the goods without a count "
                         "and without rank headers; Sell: what is left of each stash stack after the listed units, a "
                         "locked item with slot_disabled and slot_lock, one the shop doesn't buy with slot_disabled; "
                         "Buyback: the sales, newest first, with their counts; on every tab (Yura 2026-12-13) a right "
                         "click moves one unit into the list, Shift+right click a whole stack (Sell: what is left of "
                         "it; Buyback: always the whole sale), and a left click shows the item's card (no padlock); "
                         "a dimmed slot lists nothing; no slot past the tab's items, the body's panel shows there; the tooltip ends with the right-click lines ('Right click: one "
                         "to the list', 'Shift+right click: a whole stack (20)', a sale's 'Right click: to the list')"},
        "arrow": {"x": SHOP_ARROW_X, "y": SHOP_GRIDS_Y + SHOP_INSET + SHOP_PITCH * SHOP_GRID_ROWS // 2 - 8,
                  "w": 16, "h": 16, "sprite": "list_arrow",
                  "note": "centered between the left grid's scroll bar and the list's first column (a 34 px lane) and "
                          "on the grids' middle row; decoration only, not a raycast target"},
        "list": {"x": SHOP_LIST_X, "y": SHOP_GRIDS_Y, "w": SHOP_LIST_W, "h": SHOP_GRIDS_H,
                 "columns": SHOP_LIST_COLUMNS, "rows": SHOP_LIST_ROWS, "pitch": SHOP_PITCH, "slot": SHOP_SLOT,
                 "slotInset": SHOP_INSET,
                 "scrollBar": {"x": SHOP_PITCH * SHOP_LIST_COLUMNS + SHOP_INSET, "y": SHOP_INSET, "w": 12,
                               "h": SHOP_PITCH * SHOP_LIST_ROWS},
                 "count": {"widest": "9999",
                           "note": "a line's count, top left as every slot's (x 4, y 4, colors.text.digits): up to 4 "
                                   "digits, a Buy line's widest (20 px of the icon's 32)"},
                 "note": "the right grid, the tab's list (UiConfig.ShopListColumns and ShopListRows take columns and "
                         "rows; rows are the rows shown at once), scrolled by whole rows through the shared SlotGrid "
                         "as the left grid (scroll_track, scroll_thumb; the track's place kept when nothing scrolls); "
                         "up to UiConfig.ShopListCapacity lines on every tab (config, not the manifest; Buyback's "
                         "list at most EconomyRules.BuybackCapacity, its sales; decision 25, Yura 2026-12-14); lines "
                         "from the first slot in the order they were listed, each as a slot with the line's count, "
                         "then empty slots (slot_back in colors.emptySlot and the frame) up to the end of the row "
                         "that holds the next line's place, at least the slots shown at once, at most the capacity "
                         "(decision 26), so the bar scrolls only over the lines and the room for one more; empty, "
                         "the list has no empty text, only its empty slots (the left grid's empty texts stay); a "
                         "confirmed sale longer than EconomyRules.BuybackCapacity keeps only its last "
                         "BuybackCapacity lines in buyback (Yura 2026-12-13, 21:22); a pick out of sight scrolls the "
                         "list to show its line (decision 27); a right click on a line takes one unit "
                         "back, Shift+right click the whole line (a sale's line goes whole), a left click shows its "
                         "card; its tooltip ends with 'Right click: one back', 'Shift+right click: the whole line' (a "
                         "sale's 'Right click: back'); the filter never touches the list (decision 21): a line outside "
                         "the chosen category stays listed and drawn; a waiting list draws as it is (frozen, decision "
                         "15)"},
        "gold": shop_field(SHOP_INSET, SHOP_GRID_SPAN, "Gold",
                           "under the left grid, as wide as the search: the player's gold, the top bar's number"),
        "total": shop_field(SHOP_LIST_X + SHOP_INSET, SHOP_LIST_W - 2 * SHOP_INSET, "Total",
                            "under the list, as wide as its slots and scroll bar: the sum of the list's lines' prices (decision 16; 0 "
                            "for an empty list); the amount in colors.text.warning while it is above the gold (Buy and "
                            "Buyback)"),
        "message": {"x": 0, "y": SHOP_MESSAGE_Y, "w": SHOP_CONTENT_W, "h": 12, "align": "left", "color": "warning",
                    "widest": "Only the expected item in an unlocked stash slot can be sold.",
                    "note": "the window's line, the whole content's width: the newest reason for UiConfig."
                            "RejectionSeconds (decision 18), cut with an ellipsis past its width (the widest reason "
                            "takes 302 of its 446 px in the game's font)"},
        "into": {"x": SHOP_INTO_X, "y": SHOP_BUTTONS_Y, "w": SHOP_INTO_W, "h": 16,
                 "sprites": ["button", "button_hover", "button_pressed", "button_disabled"],
                 "text": {"inset": 7, "h": 12, "color": "text", "align": "center"},
                 "widest": "Into: " + "W" * 24,
                 "note": "Buy tab only, right beside the confirm button: one text button, 'Into: Stash' or 'Into: "
                         "<name>' (the character selected in the hub); a click toggles between the two; with no "
                         "character in the hub selected it stays 'Into: Stash' with button_disabled and the tooltip "
                         "'Select a character in the village'; wide enough for 'Into: ' and a name of 24 letters "
                         "(UiConfig.NameMaxLength, which caps a group's and a character's name) at the "
                         "font's widest letter, cut with an ellipsis past that; hidden on Sell and Buyback, where "
                         "nothing moves into its place"},
        "confirm": {"x": SHOP_CONFIRM_X, "y": SHOP_BUTTONS_Y, "w": SHOP_BUTTON_W, "h": 16,
                    "labels": {"buy": "Buy", "sell": "Sell", "buyback": "Buy back"}, "widest": "Buy back",
                    "sprites": ["button", "button_hover", "button_pressed", "button_disabled"],
                    "note": "sends the shown tab's whole list as one deal; button_disabled with the reason in its "
                            "tooltip while the list is empty ('The list is empty.'), the total is above the gold on "
                            "Buy and Buyback ('Not enough gold.') or the tab waits for its answer ('Waiting for the "
                            "shop's answer.'); at the same place on every tab"},
        "reset": {"x": SHOP_RESET_X, "y": SHOP_BUTTONS_Y, "w": SHOP_BUTTON_W, "h": 16, "label": "Reset",
                  "sprites": ["button", "button_hover", "button_pressed", "button_disabled"],
                  "note": "clears the shown tab's list; button_disabled while that list is empty or waits for its "
                          "answer; at the same place on every tab, right of the confirm button"}}


def write(out):
    os.makedirs(f"{out}/UI", exist_ok=True)
    os.makedirs(f"{out}/Icons/Items", exist_ok=True)
    os.makedirs(f"{out}/Icons/Skills", exist_ok=True)
    entries = []

    def save(name, canvas, border=None, note="", pivot=(0.5, 0.5)):
        canvas.image().save(f"{out}/UI/{name}.png")
        entries.append(sprite(name, (canvas.w, canvas.h), border, note, pivot))

    c, b = kit.window()
    save("window", c, b, "frame with the title band (rows 4..15 from the top); corner brackets and wear stay in the corners")
    c, b = kit.panel()
    save("panel", c, b, "recessed inner panel")
    c, b = kit.bottom_bar()
    save("bottom_bar", c, b, "the bottom bar's frame: its center and both wings use it; same frame thickness as window")
    save("slot", kit.slot(), note="drawn over slot_back and the icon; icon at (2, 2) inside, 32x32")
    save("slot_hover", kit.slot(hover=True), note="replaces slot while hovered")
    save("slot_pressed", kit.slot_pressed(), note="replaces slot while the mouse button is down on it (bevel inverted)")
    save("slot_lock", kit.slot_lock(), note="overlay the slot's size: a padlock all in one red (dark outline) in the top-right corner "
         "(x 22..32, y 3..14) on a locked item; over the frame")
    save("slot_known", kit_m3.slot_known(), note="overlay the slot's size: a green check in the bottom-right corner "
         "(x 22..33, y 22..33) on a recipe already learned; over the frame, clear of the padlock, the count and +N")
    save("slot_disabled", kit.slot_disabled(), note="overlay the slot's size: the icon rect under black alpha 130 "
         "(colors.dim); under the frame")
    save("slot_back", kit.slot_back(), note="greys, tinted by rarity or skill role color (Image.color); 32x32 at (2, 2) inside the slot")
    for i in range(kit.LOOP_FRAMES):
        save(f"slot_loop_anim_{i:02d}", kit.slot_loop_anim(i),
             note=f"looped slot light, frame {i} of {kit.LOOP_FRAMES} (one clockwise lap); over the slot's frame")
        save(f"button_auto_anim_{i:02d}", kit.button_auto_anim(i),
             note=f"autobattle switch light while autobattle is on, frame {i} of {kit.LOOP_FRAMES}; over button_square")
    for state in ("normal", "hover", "pressed", "disabled"):
        suffix = "" if state == "normal" else f"_{state}"
        c, b = kit.button(state)
        save(f"button{suffix}", c, b, "text button; Button sprite swap; pressed: move the label 1 px down")
        c, b = kit.button_square(state)
        save(f"button_square{suffix}", c, b, "square icon button frame (the auto switch); a 20x20 glyph at (6, 6), (6, 7) when pressed")
        for g, what in (("inventory", "a satchel"), ("stats", "a bust"), ("skills", "an open book with a star")):
            save(f"button_{g}{suffix}", kit.baked_button(g, state), note=f"window button, the glyph ({what}) baked in")
    save("icon_auto", kit.glyph("auto"), note="20x20 glyph: the autobattle switch, on button_square at (6, 6), in both "
         "states (Yura, 2026-12-10); on and off differ only by the button_auto_anim light")
    save("icon_manual", kit.glyph("manual"), note="20x20 glyph: manual control; unused since 2026-12-10 (the switch "
         "always shows icon_auto), kept")
    for d in ("up", "down"):
        for state in ("normal", "hover", "pressed", "disabled"):
            suffix = "" if state == "normal" else f"_{state}"
            save(f"page_{d}{suffix}", kit.page_button(d, state),
                 note="skill bar page switcher, 11x11" + ("; disabled on the first (up) or last (down) page" if state == "disabled" else ""))
    for locked in (True, False):
        for state in ("normal", "hover", "pressed"):
            suffix = "" if state == "normal" else f"_{state}"
            save(f"lock_{'closed' if locked else 'open'}{suffix}", kit.lock_button(locked, state),
                 note="skill bar layout lock, 11x12, Button sprite swap; " + (
                     "locked: the slots can't be dragged, swapped or removed" if locked else "unlocked: the layout is editable"))
    for state in ("normal", "hover", "pressed"):
        suffix = "" if state == "normal" else f"_{state}"
        save(f"close{suffix}", kit_m2.close_button(state), note="window close button, 11x11, Button sprite swap; on the "
             "title band at (w - 29, 4) from the window's top left (clear of the corner bracket)")
    c, b = kit.tooltip()
    save("tooltip", c, b, "tooltip frame; text inset 6 px; the slimmer frame keeps it apart from windows")
    c, b = kit.tab()
    save("tab", c, b, "window tab, not selected; tabs sit on the panel's top edge, the active one overlaps it by 1 px")
    c, b = kit.tab(active=True)
    save("tab_active", c, b, "window tab, selected: open at the foot, joins the panel under it")
    c, b = kit.scroll_track()
    save("scroll_track", c, b, "vertical scrollbar track, 12 px wide (Sliced along its height)")
    c, b = kit.scroll_thumb()
    save("scroll_thumb", c, b, "scrollbar thumb, 8 px wide, inside the track at x 2 (Sliced along its height)")
    save("icon_combat", kit.icon_small("combat"), note="16x16 group panel icon: in combat (crossed swords)")
    save("icon_dead", kit.icon_small("dead"), note="16x16 group panel icon: dead (a skull)")
    c, b = kit.bar_back()
    save("bar_back", c, b, "track; a fill sits inside with a 2 px inset (8 px tall)")
    save("bar_health", kit.bar_health(), note="fill, 8 px tall; Image Filled Horizontal (or Simple stretched)")
    save("bar_xp", kit.bar_xp(), note="experience fill, 8 px tall, in bar_back; Image Filled Horizontal (or Simple stretched)")
    save("bar_mana", kit.bar_mana(), note="fill, 8 px tall; Image Filled Horizontal (or Simple stretched)")
    save("bar_tuck_shadow_left", kit.bar_tuck_shadow(), note="the center's shadow on the left wing; dark column on the right, "
         "against the center's left edge; Simple, stretched to the wing's height")
    save("bar_tuck_shadow_right", kit.bar_tuck_shadow(right=True), note="mirror of bar_tuck_shadow_left, on the right wing")
    for kind in kit.EQUIP_KINDS:
        save(f"slot_equip_{kind}", kit.equip(kind), note="empty equipment slot silhouette, on the icon rect (2, 2) of an empty slot")
    for name, canvas, border, note in kit_m2.sprites():
        save(name, canvas, border, note)
    known = {e["name"] for e in entries}
    for name, canvas, border, note in kit_m2.sprites_10c():   # Task 10c: the replaced ones are drawn above already
        if name not in known:
            save(name, canvas, border, note)
    for name, canvas, border, note in kit_m3.sprites():   # Plan 05 M3 (Task 11): the character windows
        save(name, canvas, border, note)
    for name, canvas, border, note in kit_m3c.sprites():   # Plan 05 M3c (Task 14g): top bar, tabs, categories
        save(name, canvas, border, note)
    for name, canvas, border, note in kit_m4b.sprites():   # Plan 05 M4b (Task 17b): the search icon
        save(name, canvas, border, note)
    for name, canvas, border, note in kit_m4c.sprites():   # Plan 05 M4c (Task 19a): the shop's list arrow
        save(name, canvas, border, note)
    for name, canvas, border, note in kit_m4d.sprites():   # Plan 05 M4d (Task 19d): the shop's filter tabs
        save(name, canvas, border, note)
    for name, canvas, border, note in kit_m5.sprites():    # Plan 05 M5 (Task 20a): quests and forge
        save(name, canvas, border, note)
    for name, canvas, border, note in kit_m5b.sprites():   # Plan 05 M5b (Task 21a): the tavern
        save(name, canvas, border, note)
    for name, canvas, border, note in kit_m5c.sprites():   # Plan 05 M5c (Task 23a): settings
        save(name, canvas, border, note)
    for name, canvas, border, note in kit_m5d.sprites():   # Plan 05 M5d (Task 25a): the Debug button
        save(name, canvas, border, note)
    for name, canvas, border, note in kit_p06m4.sprites():   # Plan 06 M4 (Task 7): the toggle's rings
        save(name, canvas, border, note)
    for name, canvas, border, note in kit_p08m2.sprites():   # Plan 08 M2 (Task 5): the quest plate's controls
        save(name, canvas, border, note)
    for name, canvas, border, note in kit_p11.sprites():   # Plan 11 (Task 4): the wiki
        save(name, canvas, border, note)
    for name, canvas, border, note in kit_marks.sprites():   # the group panel's marks of a member without autobattle
        save(name, canvas, border, note)
    map_files = {}
    for path, canvas, note in kit_m5c.map_sprites():      # Plan 05 M5c (Task 23a): the path line's goal ring
        os.makedirs(os.path.dirname(f"{out}/{path}"), exist_ok=True)
        canvas.image().save(f"{out}/{path}")
        map_files[os.path.splitext(os.path.basename(path))[0]] = {"file": path, "size": [canvas.w, canvas.h],
                                                                 "pivot": [0.5, 0.5625], "pixelsPerUnit": 64, "note": note}

    icon_map = {"items": {}, "skills": {}, "effects": {}, "classes": {}}
    os.makedirs(f"{out}/Icons/Effects", exist_ok=True)
    os.makedirs(f"{out}/Icons/Classes", exist_ok=True)
    effects = {**dict.fromkeys(kit_m2.EFFECTS, kit_m2.effect_icon), **dict.fromkeys(kit_p06m4.EFFECTS, kit_p06m4.effect_icon),
               **dict.fromkeys(icons_p06m7.EFFECTS, icons_p06m7.effect_icon),
               **dict.fromkeys(icons_p06m8.EFFECTS, icons_p06m8.effect_icon),
               **dict.fromkeys(icons_p07m1.EFFECTS, icons_p07m1.effect_icon),
               **dict.fromkeys(icons_p07m2.EFFECTS, icons_p07m2.effect_icon),
               **dict.fromkeys(icons_p07m3.EFFECTS, icons_p07m3.effect_icon),
               **dict.fromkeys(icons_p07m4.EFFECTS, icons_p07m4.effect_icon)}
    for key, draw in effects.items():
        path = f"Icons/Effects/{key}.png"
        draw(key).image().save(f"{out}/{path}")
        icon_map["effects"][key] = {"file": path, "size": [10, 10], "pivot": [0.5, 0.5]}
    for key, draw in {"warrior": kit_m2.class_icon_warrior, "archer": icons_p06m5.class_icon_archer,
                      "elemental_mage": icons_p06m6.class_icon_elemental_mage, "healer": icons_p06m7.class_icon_healer,
                      "arcane_archer": icons_p07m1.class_icon_arcane_archer, "guardian": icons_p07m4.class_icon_guardian}.items():
        path = f"Icons/Classes/{key}.png"
        draw().image().save(f"{out}/{path}")
        icon_map["classes"][key] = {"file": path, "size": [16, 16], "pivot": [0.5, 0.5]}
    for group, table, folder in (("items", {**icons.ITEMS, **icons_p06m4.ITEMS, **icons_p06m5.ITEMS, **icons_p06m6.ITEMS, **icons_p06m7.ITEMS, **icons_p07m2.ITEMS, **icons_p08m2.ITEMS, **icons_p08m3.ITEMS, **icons_p08m4.ITEMS, **icons_rank0.ITEMS, **icons_p07m4.ITEMS, **icons_armor_rank0.ITEMS}, "Items"),
                                 ("skills", {**icons.SKILLS, **icons_p06m4.SKILLS, **icons_p06m5.SKILLS, **icons_p06m6.SKILLS, **icons_p06m7.SKILLS, **icons_p06m8.SKILLS, **icons_p07m1.SKILLS, **icons_p07m2.SKILLS, **icons_p07m3.SKILLS, **icons_p07m4.SKILLS, **icons_p07m5.SKILLS}, "Skills")):
        for key, draw in table.items():
            path = f"Icons/{folder}/{key}.png"
            draw().image().save(f"{out}/{path}")
            icon_map[group][key] = {"file": path, "size": [32, 32], "pivot": [0.5, 0.5]}
            if group == "skills":
                icon_map[group][key]["role"] = SKILL_ROLES[key]

    manifest = {
        "version": 35,
        "step": "full set (Plan 05 Task 2 Step 2), the look of sample v3d; v6 adds the skill bar's layout lock; v7 adds "
                "the M2 pieces (Plan 05 Task 8b: the group panel and the groups window); v8 Yura's review of M2 (Task 10c); v9 the character windows (Plan 05 M3 Task 11); v10 Yura's notes on them (M3b); v11 the top bar, skills tabs and Dual wield (M3c Task 14g); v12 the stash and shop windows (M4b Task 17b); v13 the shop on lists (M4c Task 19a); v14 the shop's category filter (M4d Task 19d); v15 the shop's long list (M4e Task 19g); v16 the quests and forge windows, the Quests button (M5 Task 20a); v17 the tavern window (M5b Task 21a); v18 the settings window, the save message, the top bar's gear and the path goal ring (M5c Task 23a); v19 the Debug window and its button (M5d Task 25a); v20 mana, the third slider and the toggles (Plan 06 M4); v21 the bows, the archer's skills and class (Plan 06 M5); v22 the staff, the upgrades and the elemental mage (Plan 06 M6); v23 Blade storm, Cleave and Spark (Plan 06 M6); v24 the taunt, the healer and the resurrection (Plan 06 M7); v25 the charge, the force wave and the stun (Plan 06 M8); v26 both archers' new skills, their effects and the arcane archer (Plan 07 M1); v27 the elemental mage's new skills and effects, the tall staff, Spark as lightning (Plan 07 M2); v28 the main menu, Save and leave to menu (Plan 08 M2); v29 the creation screen (Plan 08 M2); v30 the quest plate (Plan 08 M2); v31 the other weapons of rank 0, the recipes, their known mark, the ingot and the steel (Plan 08 M3), the marks of a member without autobattle; v32 the wiki (Plan 11); v33 the Guardian, its skills and effects, the spears and the cuirass (Plan 07 M4); v34 Parry, Rend and Crushing blow in Whirlwind's place (Plan 07)",
        "root": "Assets/_Pit/Art",
        "paths": "every file path is relative to root",
        "wear": kit.WEAR,
        "import": {"pixelsPerUnit": PPU, "filterMode": "Point", "compression": "None", "mipmaps": False,
                   "spriteMode": "Single", "meshType": "FullRect", "borderOrder": "left, bottom, right, top (Unity's Vector4)"},
        "sprites": entries,
        "slot": {"size": [36, 36], "iconRect": {"x": 2, "y": 2, "w": 32, "h": 32},
                 "layers_bottom_first": ["slot_back (tinted)", "icon or slot_equip_<kind>", "cooldown (dark, Filled)",
                                         "slot_disabled (no charges, or the slot can't be used)",
                                         "slot | slot_hover | slot_pressed",
                                         "slot_loop_anim_<frame> (looped slots only, over the frame)",
                                         "slot_lock (locked items only)",
                                         "slot_known (recipes the player knows only)",
                                         "count text (top left, colors.text.digits)",
                                         "level text (+N of an enhanced item, bottom left at x 3, y 22, h 12, "
                                         "colors.text.digits; Yura 2026-12-12)",
                                         "hotkey text (bottom right, bar only, colors.text.hotkey)"]},
        "loop": {"frames": [f"slot_loop_anim_{i:02d}" for i in range(kit.LOOP_FRAMES)],
                 "frameCount": kit.LOOP_FRAMES, "lapSeconds": kit.LOOP_LAP,
                 "frameSeconds": round(kit.LOOP_LAP / kit.LOOP_FRAMES, 4),
                 "autoFrames": [f"button_auto_anim_{i:02d}" for i in range(kit.LOOP_FRAMES)],
                 "note": "a looped slot cycles slot_loop_anim frames over its frame (clockwise, looping, frame time = "
                         "lapSeconds / frameCount); no badge (Yura, 2026-12-10: the light alone); the autobattle switch cycles button_auto_anim frames while autobattle is on; "
                         "all run in phase; lapSeconds goes to UiConfig"},
        "toggle": kit_p06m4.TOGGLE,
        "bar": BAR,
        "groupPanel": kit_m5d.group_panel_update(GROUP_PANEL),
        "groupsWindow": GROUPS_WINDOW,
        "window": WINDOW,
        "equipSlots": EQUIP_SLOTS,
        "inventory": INVENTORY,
        "skills": SKILLS,
        "topBar": kit_m5c.top_bar_update(TOP_BAR),
        "stats": STATS,
        "enhancement": ENHANCEMENT,
        "stash": STASH,
        "shop": SHOP,
        "confirm": CONFIRM,
        "quests": kit_m5.quests_block(),
        "forge": kit_m5.forge_block(),
        "tavern": kit_m5b.tavern_block(),
        "settings": kit_m5c.settings_block(),
        "menu": kit_m5c.menu_block(),
        "newGame": kit_m5c.new_game_block(),
        "npc": kit_m5c.npc_block(),
        "questPlate": kit_p08m2.quest_plate_block(),
        "wiki": kit_p11.wiki_block(),
        "message": kit_m5c.message_block(),
        "debug": kit_m5d.debug_block(),
        "mapSprites": map_files,
        "pathLine": kit_m5c.path_line(),
        "icons": icon_map,
        "colors": {
            "rarity": RARITY_COLORS,
            "skillRole": SKILL_ROLE_COLORS,
            "text": dict(TEXT_COLORS, chosen=kit_m5c.CHOSEN),
            "emptySlot": [78, 72, 68],
            "cooldown": [0, 0, 0, 150],
            "dim": [0, 0, 0, 130],
            "modalShade": [0, 0, 0, 96],
            "loop": {"light": list(kit.LOOP[0]), "main": list(kit.LOOP[1]), "shade": list(kit.LOOP[2]),
                     "coin": list(kit.LOOP_COIN)},
        },
    }
    with open(f"{out}/UI/ui.manifest.json", "w", newline="\n") as f:
        json.dump(manifest, f, indent=2)


if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    kit.WEAR = "--wear" in sys.argv[1:]
    write(args[0])
