#!/usr/bin/env python3
"""Builds Client.Main/Data/S6/names_vi.json ({ "English": "Tiếng Việt" }) from the OpenMU server resx files.

X.resx holds the English text, X.vi.resx the Vietnamese one; they are matched by resource name, then the
dictionary is keyed by the English text so the client and the server messages use the same names.
Whitespace is normalised (trimmed, doubled spaces collapsed); the client does the same when it looks a name up.
Entries identical in both languages are omitted.
Names the client has but the server spells differently are mapped by ALIASES; names the server never had
(master tree, Season 6 client skills...) are written in MANUAL, in the style of the server texts. When the same English text has different Vietnamese texts,
the file earlier in RESX_ORDER wins (conflicts are printed). Run from the repo root:
    python3 tools/build_vi_names.py [path/to/openmu/src/Persistence/Initialization/Properties]
"""
import json
import sys
import unicodedata
import xml.etree.ElementTree as ET
from pathlib import Path

# Fixed priority order: the first file that defines an English text decides its translation.
RESX_ORDER = [
    "ItemNames", "SkillNames", "CharacterClassNames", "MonsterNames", "MerchantNames", "MapNames",
    "MagicEffectNames", "ItemSetNames", "MasterSkillRootNames", "WarpNames", "QuestNames",
    "ItemOptionNames", "ItemOptionTypeNames", "ItemSlotNames",
]

# Client spelling -> server English text (typos, truncated master skill names, "Wings of" / "Wing of").
# Added only when the client name and the server name are the same thing.
ALIASES = {
    # items
    "Flameberge": "Flamberge", "Lightning Sword": "Lighting Sword", "Nikea Axe": "Nikkea Axe",
    "Striker Scepter": "Stryker Scepter", "Chaos Lighting Staff": "Chaos Lightning Staff",
    "Mystery Stick": "Mistery Stick", "Book of Shamut": "Book of Sahamutt",
    "Divine Stick of the Archangel": "Divine Stick of Archangel", "Red Spirit Armor": "Red Sprit Armor",
    "Wings of Spirit": "Wings of Spirits", "Wings of Storm": "Wing of Storm", "Wings of Eternal": "Wing of Eternal",
    "Wings of Illusion": "Wing of Illusion", "Wings of Ruin": "Wing of Ruin", "Wings of Dimension": "Wing of Dimension",
    "Wizards Ring": "Wizard's Ring", "Reset Fruit Strength": "Reset Fruit (Strength)", "Reset Fruit Energy": "Reset Fruit (Energy)",
    "Lower refining stone": "Lower refine stone", "Higher refining stone": "Higher refine stone",
    # monsters and NPCs
    "Wolf Statue": "Wolf Status", "Crown Switch": "Crown Switch2", "Wolf Altar 1": "Wolf Altar1", "Wolf Altar 2": "Wolf Altar2",
    "Wolf Altar 3": "Wolf Altar3", "Wolf Altar 4": "Wolf Altar4", "Wolf Altar 5": "Wolf Altar5", "Soccer Ball": "Soccerball",
    "Leo the Helper": "Leo The Helper", "Pasi, the Mage": "Pasi The Mage", "Adviser Jerint": "Adviser Jerinteu",
    "Zienna, the Weapons Merchant": "Zienna The Weapons Merchant", "BloodyWolf": "Bloody Wolf", "IronWheel": "Iron Wheel",
    "Maya Hand Left": "Maya (Hand Left)", "Maya Hand Right": "Maya (Hand Right)", "Twin Tail": "Twin Tale",
    "Scout (Hero)": "Scout(Hero)", "Werewolf (Hero)": "Werewolf(Hero)",
    # maps
    "Elbeland": "Elveland", "Land of Trials": "Land_of_Trials", "Land Of Trials": "Land_of_Trials", "Land of Trial": "Land_of_Trials",
    "Loren Market": "LorenMarket", "Valley Of Loren": "Valley of Loren", "Cry Wolf": "Crywolf Fortress", "Crywolf": "Crywolf Fortress",
    "Barracks": "Barracks of Balgass", "Balgass Barracks": "Barracks of Balgass", "Refuge": "Balgass Refuge",
    "Swamp of Peace": "PeaceSwamp", "Kanturu Remain (RELICS)": "KanturuRelics", "Kanturu Remain": "KanturuRelics",
    "Kanturu (RUINS)": "KanturuRuins1",
    # skills: master skill names the server truncated ("Strengthener" = "Streng", "Increase" = "Inc"...)
    "Shied-Burn": "Shield-Burn", "Doppeganger Self Explosion Skill": "Doppelganger Self Explosion",
    "PvP Defence Rate Increase": "PvP Defence Rate Inc", "Automatic Mana Recovery Increase": "Automatic Mana Rec Inc",
    "Poison Resistance Increase": "Poison Resistance Inc", "SD Recovery Speed Increase": "SD Recovery Speed Inc",
    "Automatic HP Recovery Increase": "Automatic HP Rec Inc", "Lightning Resistance Increase": "Lightning Resistance Inc",
    "Automatic AG Recovery Increase": "Automatic AG Rec Inc", "Defense Success Rate Increase": "Defense Success Rate Inc",
    "Attack Success Rate Increase": "Attack Succ Rate Inc",
    "Falling Slash Strengthener": "Falling Slash Streng", "Twisting Slash Strengthener": "Twisting Slash Streng",
    "Rageful Blow Strengthener": "Rageful Blow Streng", "Two-handed Sword Strengthener": "Two-handed Sword Stren",
    "One-handed Sword Strengthener": "One-handed Sword Stren", "Two-handed Sword Mastery": "Two-handed Sword Mast",
    "One-handed Sword Mastery": "One-handed Sword Mast", "Swell Life Strengthener": "Swell Life Strengt",
    "Monster Attack SD Increment": "Monster Attack SD Inc", "Monster Attack Life Increment": "Monster Attack Life Inc",
    "Monster Attack Mana Increment": "Monster Attack Mana Inc", "Minimum Attack Power Increase": "Minimum Attack Power Inc",
    "Minimum Wizardry Increase": "Minimum Wizardry Inc", "Minimum Wizardry/Curse Increase": "Minimum Wiz/Curse Inc",
    "Evil Spirit Strengthener": "Evil Spirit Streng", "One-handed Staff Strengthener": "One-handed Staff Stren",
    "Two-handed Staff Strengthener": "Two-handed Staff Stren", "One-handed Staff Mastery": "One-handed Staff Mast",
    "Two-handed Staff Mastery": "Two-handed Staff Mast", "Soul Barrier Strengthener": "Soul Barrier Strength",
    "Soul Barrier Proficiency": "Soul Barrier Proficie", "Summoned Monster Strengthener (1": "Summoned Monster Str (1)",
    "Summoned Monster Strengthener (2": "Summoned Monster Str (2)", "Defense Increase Strengthener": "Defense Increase Str",
    "Attack Increase Strengthener": "Attack Increase Str", "Infinity Arrow Strengthener": "Infinity Arrow Str",
    "Lightning Tome Strengthener": "Lightning Tome Stren", "Chain Lightning Strengthener": "Chain Lightning Str",
    "Lightning Shock Strengthener": "Lightning Shock Str", "Other World Tome Strengthener": "Other World Tome Streng",
    "Power Slash Strengthener": "Power Slash Streng", "Blood Attack Strengthener": "Blood Attack Strengthen",
    "Fire Burst Strengthener": "Fire Burst Streng", "Force Wave Strengthener": "Force Wave Streng",
    "Dark Horse Strengthener (1)": "Dark Horse Streng (1)", "Critical DMG Increase PowUp": "Critical DMG Inc PowUp",
    "Critical DMG Increase PowUp (2)": "Crit DMG Inc PowUp (2)", "Critical DMG Increase PowUp (3)": "Crit DMG Inc PowUp (3)",
    "Earthshake Strengthener": "Earthshake Streng", "Fire Scream Strengthener": "Fire Scream Stren",
    "Dark Spirit Strengthener": "Dark Spirit Str", "Dark Spirit Strengthener (2)": "Dark Spirit Str (2)",
    "Dark Spirit Strengthener (3)": "Dark Spirit Str (3)", "Use Scepter : Pet Strengthener": "Use Scepter : Pet Str",
    "Command Attack Increase": "Command Attack Inc", "Pet Durability Strengthener": "Pet Durability Str",
    "Def SuccessRate Increase PowUp": "Def SuccessRate IncPowUp", "Def Success Rate Strengthener": "Def SuccessRate IncPowUp",
    "DefSuccessRate Increase Mastery": "DefSuccessRate IncMastery", "Expansion of Wizardry Strengthen": "Expansion of Wiz Streng",
    "Recover Mana from Monster Kills": "Recover Mana Monster Kills",
}

# English -> Vietnamese for client names the server never had (Season 6 client skills, master tree names that are not
# in the server texts, map list). Same vocabulary as SkillNames.vi.resx: "Cường hóa" = Strengthener / PowUp,
# "Thông thạo" = Mastery, "Thành thạo" = Proficiency, "Tăng" = Increase.
MANUAL = {
    "Cast Invincibility": "Vô địch khi thi triển", "Armor Set Bonus Increase": "Tăng thưởng bộ giáp", "Vengeance": "Báo Thù",
    "Energy Increase": "Tăng năng lượng", "Stamina Increase": "Tăng thể lực", "Agility Increase": "Tăng nhanh nhẹn",
    "Strength Increase": "Tăng sức mạnh", "Iron Defense": "Phòng Thủ Sắt", "Iron Defense Strengthener": "Cường hóa Phòng Thủ Sắt",
    "Defense Switch": "Chuyển Phòng Thủ", "Attack Rate": "Tỉ lệ tấn công",
    "Wing of Storm Absorption PowUp": "Cường hóa hấp thụ Cánh Bão Tố", "Wing of Storm Defense PowUp": "Cường hóa phòng thủ Cánh Bão Tố",
    "Wing of Storm Attack PowUp": "Cường hóa tấn công Cánh Bão Tố",
    "Eternal Wings Absorption PowUp": "Cường hóa hấp thụ Cánh Vĩnh Hằng", "Eternal Wings Defense PowUp": "Cường hóa phòng thủ Cánh Vĩnh Hằng",
    "Eternal Wings Attack PowUp": "Cường hóa tấn công Cánh Vĩnh Hằng",
    "Illusion Wings Absorption PowUp": "Cường hóa hấp thụ Cánh Ảo Ảnh", "Illusion Wings Defense PowUp": "Cường hóa phòng thủ Cánh Ảo Ảnh",
    "Illusion Wings Attack PowUp": "Cường hóa tấn công Cánh Ảo Ảnh",
    "DimensionWings Absorb PowUp": "Cường hóa hấp thụ Cánh Không Gian", "DimensionWings Defense PowUp": "Cường hóa phòng thủ Cánh Không Gian",
    "DimensionWings Attack PowUp": "Cường hóa tấn công Cánh Không Gian",
    "Wing of Ruin Absorption PowUp": "Cường hóa hấp thụ Cánh Hủy Diệt", "Wing of Ruin Defense PowUp": "Cường hóa phòng thủ Cánh Hủy Diệt",
    "Wing of Ruin Attack PowUp": "Cường hóa tấn công Cánh Hủy Diệt",
    "Emperor Cape Absorption PowUp": "Cường hóa hấp thụ Áo Choàng Hoàng Đế", "Emperor Cape Defense PowUp": "Cường hóa phòng thủ Áo Choàng Hoàng Đế",
    "Emperor Cape Attack PowUp": "Cường hóa tấn công Áo Choàng Hoàng Đế",
    "Reigning Cloak Absorption PowUp": "Cường hóa hấp thụ Áo Choàng Thống Trị", "Reigning Cloak Defense PowUp": "Cường hóa phòng thủ Áo Choàng Thống Trị",
    "Reigning Cloak Attack PowUp": "Cường hóa tấn công Áo Choàng Thống Trị",
    "Strike of Destruction Strengthen": "Cường hóa Đòn Hủy Diệt", "Strike of Destruction Proficienc": "Thành thạo Đòn Hủy Diệt",
    "Strike of Destruction Mastery": "Thông thạo Đòn Hủy Diệt", "Death Stab Proficiency": "Thành thạo Đâm Tử Thần",
    "Death Stab Mastery": "Thông thạo Đâm Tử Thần",
    "Maximum AG Increase": "Tăng AG tối đa", "Maximum Attack Power Increase": "Tăng lực tấn công tối đa",
    "Maximum Wizardry Increase": "Tăng phép thuật tối đa", "Maximum Wizardry/Curse Increase": "Tăng phép/nguyền rủa tối đa",
    "Blood Storm": "Bão Máu", "Blood Storm Strengthener": "Cường hóa Bão Máu", "Combo Strengthener": "Cường hóa Combo",
    "Meteor Strengthener": "Cường hóa Thiên Thạch", "Meteor Mastery": "Thông thạo Thiên Thạch",
    "Ice Storm Strengthener": "Cường hóa Bão Băng", "Ice Storm Mastery": "Thông thạo Bão Băng",
    "Nova Strengthener": "Cường hóa Nova", "Nova Cast Strengthener": "Cường hóa thi triển Nova",
    "Expansion of Wizardry Mastery": "Thông thạo Mở Rộng Phép Thuật",
    "Multi-Shot Strengthener": "Cường hóa Bắn Nhiều Tên", "Multi-Shot Mastery": "Thông thạo Bắn Nhiều Tên",
    "Summoned Monster Strengthener (3": "Cường hóa quái triệu hồi (3)", "Cure": "Chữa Trị",
    "Party Healing": "Hồi Máu Nhóm", "Party Healing Strengthener": "Cường hóa Hồi Máu Nhóm", "Bless": "Ban Phước",
    "Bless Strengthener": "Cường hóa Ban Phước", "Poison Arrow": "Mũi Tên Độc", "Poison Arrow Strengthener": "Cường hóa Mũi Tên Độc",
    "Summon Satyros": "Triệu Hồi Satyros",
    "Weakness Strengthener": "Cường hóa Suy Yếu", "Innovation Strengthener": "Cường hóa Đổi Mới", "Blind": "Mù Mắt",
    "Blind Strengthener": "Cường hóa Mù Mắt", "Drain Life Mastery": "Thông thạo Hút Sinh Lực", "Berserker Mastery": "Thông thạo Cuồng Chiến",
    "Swell Life Mastery": "Thông thạo Tăng Sinh Lực", "Soul Barrier Mastery": "Thông thạo Kết Giới Linh Hồn",
    "Flame Strike Strengthener": "Cường hóa Đòn Lửa", "Flame Strike Mastery": "Thông thạo Đòn Lửa",
    "Fire Slash Mastery": "Thông thạo Chém Lửa", "Ice Mastery": "Thông thạo Băng", "Fire Scream Mastery": "Thông thạo Tiếng Thét Lửa",
    "Earth Prison": "Nhà Tù Đất", "Earth Prison Strengthener": "Cường hóa Nhà Tù Đất",
    "Gigantic Storm Strengthener": "Cường hóa Bão Khổng Lồ", "Electric Spark Strengthener": "Cường hóa Tia Lửa Điện",
    "Chaotic Diseier Strengthener": "Cường hóa Hỗn Loạn", "Adds Command Stat": "Cộng thêm Chỉ huy",
    "Critical Damage Increase Mastery": "Thông thạo tăng sát thương chí mạng",
    "Dark Spirit Strengthener (4)": "Cường hóa Quạ Đen (4)", "Dark Spirit Strengthener (5)": "Cường hóa Quạ Đen (5)",
    "Spirit Lord": "Chúa Tể Linh Hồn", "Dragon Slasher Strengthener": "Cường hóa Trảm Rồng", "Dragon Slasher Mastery": "Thông thạo Trảm Rồng",
    "Dragon Roar Mastery": "Thông thạo Rồng Gầm", "Chain Drive Mastery": "Thông thạo Liên Hoàn Quyền",
    "Dark Side Mastery": "Thông thạo Mặt Tối", "Blood Howling": "Tiếng Hú Máu", "Blood Howling Strengthener": "Cường hóa Tiếng Hú Máu",
    "Increases critical damage rate": "Tăng tỉ lệ sát thương chí mạng", "Increases Critical Damage Chance": "Tăng tỉ lệ sát thương chí mạng",
    "Increases excellent damage rate": "Tăng tỉ lệ sát thương hoàn hảo", "Increase Excellent Damage Chance": "Tăng tỉ lệ sát thương hoàn hảo",
    "Increases double damage rate": "Tăng tỉ lệ sát thương gấp đôi", "Increase Double Damage Chance": "Tăng tỉ lệ sát thương gấp đôi",
    "Increases triple damage rate": "Tăng tỉ lệ sát thương gấp ba", "Increase Triple Damage Chance": "Tăng tỉ lệ sát thương gấp ba",
    "Increases chance of ignore Def": "Tăng tỉ lệ bỏ qua phòng thủ", "Increase Ignore Def Chance": "Tăng tỉ lệ bỏ qua phòng thủ",
    "Restores all HP": "Hồi đầy HP", "Recovers HP Fully": "Hồi đầy HP", "Restores all Mana": "Hồi đầy mana", "Recover Mana Fully": "Hồi đầy mana",
    "Restores all SD": "Hồi đầy SD", "Recovers SD Fully": "Hồi đầy SD",
    "Increase Energy": "Tăng năng lượng", "Increase Agility": "Tăng nhanh nhẹn", "Increase Strength": "Tăng sức mạnh", "Increase HP": "Tăng HP",
    "Increase Maximum AG": "Tăng AG tối đa", "Increase Maximum Attack Power": "Tăng lực tấn công tối đa", "Increase Set Defense": "Tăng phòng thủ bộ",
    # bare event names (the server only has the numbered "Devil Square 1" ...)
    "Devil Square": "Quảng Trường Quỷ", "Blood Castle": "Huyết Lâu", "Chaos Castle": "Hỗn Nguyên Lâu", "Illusion Temple": "Đền Ảo Ảnh",
    # Jewel of Harmony option names (JewelOfHarmonyOption_eng.bmd)
    "Min. attack increase": "Tăng tấn công tối thiểu", "Max. attack increase": "Tăng tấn công tối đa",
    "Required strength decrease": "Giảm sức mạnh yêu cầu", "Required agility decrease": "Giảm nhanh nhẹn yêu cầu",
    "Attack increase(Min,Max)": "Tăng tấn công (tối thiểu, tối đa)", "Critical damage increase": "Tăng sát thương chí mạng",
    "Skill attack increase": "Tăng sát thương kỹ năng", "Attack sucess rate increase(PVP)": "Tăng tỉ lệ tấn công thành công (PvP)",
    "Attack success rate increase(PVP)": "Tăng tỉ lệ tấn công thành công (PvP)",
    "SD decrement increase": "Tăng giảm SD", "SD bypass rate increase": "Tăng tỉ lệ xuyên SD", "Wizardry increase": "Tăng sát thương phép",
    "Defense increase": "Tăng phòng thủ", "Max. AG increase": "Tăng AG tối đa", "Max. HP increase": "Tăng HP tối đa",
    "Life auto increment increase": "Tăng hồi sinh lực tự động", "Mana auto increment increase": "Tăng hồi mana tự động",
    "Defense success rate increase(PVP)": "Tăng tỉ lệ phòng thủ thành công (PvP)", "Damage decrement increase": "Tăng giảm sát thương",
    "SD ratio increase": "Tăng tỉ lệ SD",
    # socket option names (socketitem_eng.bmd)
    "(Level type)Attack/Wizardry increase": "(Theo cấp) Tăng tấn công/phép", "Attack speed increase": "Tăng tốc độ tấn công",
    "Maximum attack/Wizardry increase": "Tăng tấn công/phép tối đa", "Minimum attack/Wizardry increase": "Tăng tấn công/phép tối thiểu",
    "Attack/Wizardry increase": "Tăng tấn công/phép", "AG cost decrease": "Giảm tiêu hao AG", "Block rating increase": "Tăng tỉ lệ đỡ đòn",
    "Shield protection increase": "Tăng bảo vệ của khiên", "Damage reduction": "Giảm sát thương", "Damage reflection": "Phản sát thương",
    "Monster destruction for the Life increase": "Tăng sinh lực khi tiêu diệt quái", "Monster destruction for the Mana increase": "Tăng mana khi tiêu diệt quái",
    "Attack rating increase": "Tăng tỉ lệ tấn công", "Item durability increase": "Tăng độ bền vật phẩm",
    "Automatic Life recovery increase": "Tăng hồi sinh lực tự động", "Maximum Life increase": "Tăng sinh lực tối đa",
    "Maximum Mana increase": "Tăng mana tối đa", "Automatic Mana recovery increase": "Tăng hồi mana tự động",
    "Maximum AG increase": "Tăng AG tối đa", "AG value increase": "Tăng giá trị AG", "Excellent damage increase": "Tăng sát thương hoàn hảo",
    "Excellent damage rate increase": "Tăng tỉ lệ sát thương hoàn hảo", "Critical damage rate increase": "Tăng tỉ lệ sát thương chí mạng",
    "Health increase": "Tăng sinh lực", "Attack power increase": "Tăng lực tấn công", "Double damage rate increase": "Tăng tỉ lệ nhân đôi sát thương",
    "Opponent defensibility ignorance attack": "Đòn tấn công bỏ qua phòng thủ đối phương",
    # item effects / buffs / misc client fallbacks
    "Attack Speed": "Tốc độ tấn công", "Damage": "Sát thương", "Maximum Health": "Sinh lực tối đa", "Maximum Mana": "Mana tối đa",
    "Experience Rate": "Tỉ lệ kinh nghiệm", "Drop Rate": "Tỉ lệ rơi đồ", "Sustenance": "Dinh dưỡng", "Strength": "Sức mạnh",
    "Agility": "Nhanh nhẹn", "Vitality": "Thể lực", "Energy": "Năng lượng", "Command": "Chỉ huy", "Physical Damage": "Sát thương vật lý",
    "Wizardry Damage": "Sát thương phép", "Mobility": "Khả năng di chuyển", "Item effect": "Hiệu ứng vật phẩm",
    "Remedy of Love": "Thuốc Tình Yêu", "Follow": "Đi theo", "Auto-attack": "Tự động tấn công",
    "Attack with Character": "Cùng nhân vật tấn công", "Attack Target": "Tấn công mục tiêu",
    "Critical Damage": "Sát Thương Chí Mạng", "AG Recovery": "Hồi AG", "Mana Increase": "Tăng Mana", "Removal Magic": "Xóa Phép",
    "Skill Addition": "Cộng Kỹ Năng", "Game Master": "Quản Trị Viên", "Defense Reduction": "Giảm Phòng Thủ",
    "Attack Reduction": "Giảm Tấn Công", "Magic Reduction": "Giảm Phép", "Restraint": "Trói Buộc",
    "Swell of Magic Power": "Tăng Sức Mạnh Phép Thuật", "Blow of Destruction": "Đòn Hủy Diệt", "Unknown Drop": "Vật phẩm rơi không rõ",
    "Priestess Sevina": "Nữ Tư Tế Sevina",
    "Companion": "Đồng hành", "Unknown Item": "Vật phẩm không rõ", "Unknown item": "Vật phẩm không rõ", "Item": "Vật phẩm",
    # classes, monsters and maps the server has under another name
    "Elf": "Tiên Nữ", "Blood Soldier": "Huyết Binh", "Uruk Mountain": "Núi Uruk", "Refine Tower": "Tháp Tinh Luyện",
    "Dungeon 1": "Hầm Ngục 1", "Dungeon 2": "Hầm Ngục 2", "Dungeon 3": "Hầm Ngục 3", "Lost Tower 1": "Tháp Lạc Lối 1", "Lost Tower 2": "Tháp Lạc Lối 2", "Lost Tower 3": "Tháp Lạc Lối 3", "Lost Tower 4": "Tháp Lạc Lối 4", "Lost Tower 5": "Tháp Lạc Lối 5", "Lost Tower 6": "Tháp Lạc Lối 6", "Lost Tower 7": "Tháp Lạc Lối 7",
}

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_SRC = ROOT.parent / "openmu/src/Persistence/Initialization/Properties"
OUT = ROOT / "Client.Main/Data/S6/names_vi.json"


def clean(text):
    """NFC and single spaces: client data has stray spaces ("Titan  Helm", "Hyon ")."""
    return " ".join(unicodedata.normalize("NFC", text).split())


def read(path):
    values = {}
    for data in ET.parse(path).getroot().iter("data"):
        value = data.find("value")
        if value is not None and value.text:
            values[data.get("name")] = clean(value.text)
    return values


def main():
    src = Path(sys.argv[1]) if len(sys.argv) > 1 else DEFAULT_SRC
    names = {}
    for stem in RESX_ORDER:
        en, vi = read(src / f"{stem}.resx"), read(src / f"{stem}.vi.resx")
        for key, english in en.items():
            viet = vi.get(key)
            if not english or not viet or viet == english:
                continue
            if english in names and names[english] != viet:
                print(f"conflict '{english}': keep '{names[english]}', skip '{viet}' ({stem})")
                continue
            names.setdefault(english, viet)
    for client, server in ALIASES.items():
        if server in names:
            names.setdefault(clean(client), names[server])
        else:
            print(f"alias '{client}' -> '{server}': server text not translated or missing")
    for english, viet in MANUAL.items():
        names.setdefault(clean(english), clean(viet))
    OUT.write_text(json.dumps(dict(sorted(names.items())), ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    print(f"{len(names)} names -> {OUT}")


if __name__ == "__main__":
    main()
