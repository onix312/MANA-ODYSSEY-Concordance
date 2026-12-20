#!/usr/bin/env python3
"""Comprehensive static validator for MANA ODYSSEY: Concordance."""
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
MO_REF = ROOT / "Reference" / "ManaOdyssey"
if not MO_REF.exists():
    MO_REF = Path("/tmp/manaodyssey_ref")
VFX_FILE = Path("/tmp/mo_vfx_names.txt")

errors = []
warnings = []


def err(msg):
    errors.append(msg)
    print(f"[ERROR] {msg}")


def warn(msg):
    warnings.append(msg)
    print(f"[WARN]  {msg}")


# 1. XML well-formedness & collect all local defs (skip Reference/ mirror)
xml_files = sorted(p for p in ROOT.rglob("*.xml") if "Reference" not in p.relative_to(ROOT).parts)
local_defs = {}      # defName -> (tag, file)
local_def_names = set()
spell_trees = []
spell_defs = []
keyed_en = set()
keyed_ru = set()
tex_refs = []
icon_refs = []
cs_class_refs = []
mo_class_refs = []
hediff_refs = []
research_refs = []
thought_refs = []

for xf in xml_files:
    rel = xf.relative_to(ROOT)
    try:
        tree = ET.parse(xf)
        root = tree.getroot()
    except ET.ParseError as e:
        err(f"XML parse error in {rel}: {e}")
        continue

    if "Languages/English/Keyed" in str(rel):
        for ch in root:
            keyed_en.add(ch.tag)
        continue
    if "Languages/Russian/Keyed" in str(rel):
        for ch in root:
            keyed_ru.add(ch.tag)
        continue
    if "DefInjected" in str(rel) or "Patches" in str(rel) or str(rel) in ("About/About.xml", "LoadFolders.xml"):
        continue

    # Collect defs
    for d in root:
        dn_el = d.find("defName")
        if dn_el is not None and dn_el.text:
            dn = dn_el.text.strip()
            if dn in local_defs:
                err(f"Duplicate defName '{dn}' in {rel} (already in {local_defs[dn][1]})")
            local_defs[dn] = (d.tag, str(rel))
            local_def_names.add(dn)
        if d.tag == "ManaOdyssey.MagicTreeDef":
            spell_trees.append((rel, d))
        if d.tag == "ManaOdyssey.SpellDef":
            spell_defs.append((rel, d))

    # Collect class references
    for el in root.iter():
        cls = el.attrib.get("Class", "")
        if cls.startswith("ManaOdysseyConcordance."):
            cs_class_refs.append((str(rel), cls.split(".", 1)[1]))
        elif cls.startswith("ManaOdyssey."):
            mo_class_refs.append((str(rel), cls.rsplit(".", 1)[1]))

        if el.tag == "texPath" and el.text:
            t = el.text.strip()
            if t.startswith("Things/") and ("MOC_" in t or "MO_ManaCrystal_" in t):
                tex_refs.append((str(rel), t))
        if el.tag == "iconPath" and el.text:
            t = el.text.strip()
            if "Concordance" in t:
                icon_refs.append((str(rel), t))
        if el.tag == "hediff" and el.text and el.text.strip().startswith("MOC_"):
            hediff_refs.append((str(rel), el.text.strip()))
        if el.tag == "thought" and el.text and el.text.strip().startswith("MOC_"):
            thought_refs.append((str(rel), el.text.strip()))
        if el.tag == "researchPrerequisite" and el.text:
            research_refs.append((str(rel), el.text.strip()))
        if el.tag == "prerequisites":
            for li in el.findall("li"):
                if li.text:
                    research_refs.append((str(rel), li.text.strip()))

print(f"Parsed {len(xml_files)} XML files; collected {len(local_defs)} local defs.")

# Collect base MO defs if available
mo_defs = set()
mo_classes = set()
if MO_REF.exists():
    for xf in (MO_REF / "Defs").rglob("*.xml"):
        try:
            r = ET.parse(xf).getroot()
            for d in r:
                dn = d.find("defName")
                if dn is not None and dn.text:
                    mo_defs.add(dn.text.strip())
        except ET.ParseError:
            pass
    for csf in (MO_REF / "Source").rglob("*.cs"):
        txt = csf.read_text(encoding="utf-8", errors="ignore")
        for m in re.finditer(r"\bclass\s+([A-Za-z_][A-Za-z0-9_]*)", txt):
            mo_classes.add(m.group(1))
    print(f"Loaded {len(mo_defs)} base MO defs and {len(mo_classes)} base MO classes.")

# 2. Check VFX names
valid_vfx = set()
if VFX_FILE.exists():
    valid_vfx = set(line.strip() for line in VFX_FILE.read_text().splitlines() if line.strip())
else:
    warn("/tmp/mo_vfx_names.txt missing; skipping VFX validation")

for rel, sp in spell_defs:
    dn = sp.find("defName").text.strip()
    steps = sp.findall("./steps/li")
    if not steps:
        err(f"{rel} {dn}: no <steps>")
    step_ids = []
    for st in steps:
        fx = st.find("fx")
        if fx is not None and fx.text:
            fxn = fx.text.strip()
            if valid_vfx and fxn not in valid_vfx:
                err(f"{rel} {dn}: unknown VfxDef '{fxn}'")
        aft = st.find("after")
        if aft is not None and aft.text and aft.text.strip() not in step_ids:
            err(f"{rel} {dn}: step <after> '{aft.text.strip()}' does not refer to earlier step id")
        sid = st.find("id")
        if sid is not None and sid.text:
            step_ids.append(sid.text.strip())
    for ef in sp.findall("./cast/effects/li"):
        on_el = ef.find("on")
        if on_el is not None and on_el.text and on_el.text.strip() not in step_ids:
            err(f"{rel} {dn}: effect <on> '{on_el.text.strip()}' not in step ids {step_ids}")
        rd = ef.find("runeDef")
        if rd is not None and rd.text and rd.text.strip() not in local_def_names:
            err(f"{rel} {dn}: missing runeDef '{rd.text.strip()}'")
        th = ef.find("thing")
        if th is not None and th.text:
            tn = th.text.strip()
            if tn not in local_def_names and tn not in mo_defs:
                err(f"{rel} {dn}: unknown <thing> '{tn}'")
    # Verify spell icon exists
    icon_p = ROOT / "UI" / "Concordance" / "SpellIcons" / f"{dn}.png"
    if not icon_p.exists():
        err(f"Missing spell icon PNG: {icon_p.relative_to(ROOT)}")

# Check ConcordanceAffinities.cs fallback VFX + medallions
aff_cs = (ROOT / "Source" / "ManaOdysseyConcordance" / "ConcordanceAffinities.cs").read_text(encoding="utf-8")
for m in re.finditer(r'"(MO_[^"]+)"', aff_cs):
    fx = m.group(1)
    if valid_vfx and fx not in valid_vfx:
        err(f"ConcordanceAffinities.cs: unknown VFX '{fx}'")
for m in re.finditer(r'new\s+ConcordanceAffinity\s*\(\s*"([A-Za-z]+)"', aff_cs):
    k = m.group(1)
    for sub in (f"UI/Concordance/Medallions/{k}.png", f"Textures/UI/Concordance/Medallions/{k}.png"):
        if not (ROOT / sub).exists():
            err(f"Missing medallion PNG: {sub}")
    for key in (f"MO_Affinity_{k}", f"MO_Grimoire_Role_{k}", f"MO_Grimoire_Line_{k}"):
        if key not in keyed_en:
            err(f"Missing EN Keyed string: {key}")
        if key not in keyed_ru:
            err(f"Missing RU Keyed string: {key}")

# 3. Validate MagicTreeDefs
tier_lines = {-560, -1120, -1680, -2240, -2800, -3360}
for rel, td in spell_trees:
    dn = td.find("defName").text.strip()
    core_xy = tuple(float(v) for v in td.find("core").text.strip().split(","))
    coords = {"core": core_xy}
    for nd in td.findall("./nodes/li"):
        nid = nd.find("id").text.strip()
        if nid == "core":
            err(f"{rel} {dn}: node id cannot be 'core'")
        if nid in coords:
            err(f"{rel} {dn}: duplicate node id '{nid}'")
        px, py = (float(v) for v in nd.find("pos").text.strip().split(","))
        if int(round(py)) in tier_lines:
            err(f"{rel} {dn}: node '{nid}' sits directly on tier boundary y={py}")
        coords[nid] = (px, py)
        sp_el = nd.find("spell")
        if sp_el is not None and sp_el.text:
            spn = sp_el.text.strip()
            if spn not in local_def_names:
                err(f"{rel} {dn}: tree node '{nid}' references missing spell '{spn}'")
    for lk in td.findall("./links/li"):
        a, b = lk.text.strip().split()
        if a not in coords:
            err(f"{rel} {dn}: link references missing node '{a}'")
            continue
        if b not in coords:
            err(f"{rel} {dn}: link references missing node '{b}'")
            continue
        if coords[b][1] >= coords[a][1]:
            err(f"{rel} {dn}: link '{a} -> {b}' does not climb strictly (y {coords[a][1]} -> {coords[b][1]})")

# 4. Validate class refs in XML against C# source
cs_classes = set()
cs_files = sorted(
    list((ROOT / "Source" / "ManaOdysseyConcordance").glob("*.cs"))
    + list((ROOT / "Source").glob("Concordance*.cs"))
)
for cf in cs_files:
    txt = cf.read_text(encoding="utf-8")
    for m in re.finditer(r"\bclass\s+([A-Za-z_][A-Za-z0-9_]*)", txt):
        cs_classes.add(m.group(1))
    # Basic brace/paren balance & forbidden API checks
    stripped = re.sub(r"//.*", "", txt)
    stripped = re.sub(r"/\*.*?\*/", "", stripped, flags=re.S)
    stripped = re.sub(r'"(?:\\.|[^"\\])*"', '""', stripped)
    if stripped.count("{") != stripped.count("}"):
        err(f"Unbalanced braces in {cf.name}: {{={stripped.count('{')} }}={stripped.count('}')}")
    if stripped.count("(") != stripped.count(")"):
        err(f"Unbalanced parens in {cf.name}: (={stripped.count('(')} )={stripped.count(')')}")
    if ".ToVector3Shifted().DistanceTo(" in stripped:
        err(f"Forbidden Vector3.DistanceTo in {cf.name}")
    if re.search(r"\.lethal\b", stripped):
        err(f"Forbidden DamageDef.lethal in {cf.name}")
    if re.search(r"\btypeof\s*\(\s*(GrimoireArt|TreeLook)\s*\)", stripped):
        err(f"Direct typeof internal MO type in {cf.name}")
    if re.search(r"\bStruck\s*\(", stripped):
        err(f"Direct internal SpellEffect.Struck call in {cf.name}")

for rel, cn in cs_class_refs:
    if cn not in cs_classes:
        err(f"{rel}: Class ManaOdysseyConcordance.{cn} not declared in C# source!")
for rel, cn in mo_class_refs:
    if mo_classes and cn not in mo_classes:
        err(f"{rel}: Class ManaOdyssey.{cn} not found in upstream AManaOdyssey source!")

# 5. Validate ConcordanceDefOf fields against local defs
awk_cs = (ROOT / "Source" / "ManaOdysseyConcordance" / "AwakeningSystem.cs").read_text(encoding="utf-8")
m = re.search(r"public static class ConcordanceDefOf\s*\{(.*?)\}", awk_cs, flags=re.S)
if m:
    for fm in re.finditer(r"public static \w+ ([A-Za-z_][A-Za-z0-9_]*)\s*;", m.group(1)):
        dfn = fm.group(1)
        if dfn not in local_def_names and dfn not in mo_defs:
            err(f"ConcordanceDefOf.{dfn}: no matching <defName> in local or base MO XML!")

# 6. Validate textures, icons, hediffs, thoughts, research
for rel, tp in tex_refs:
    p = ROOT / "Textures" / f"{tp}.png"
    if not p.exists():
        err(f"{rel}: missing texture PNG '{p.relative_to(ROOT)}'")
for rel, ip in icon_refs:
    p = ROOT / "Textures" / f"{ip}.png"
    if not p.exists():
        err(f"{rel}: missing icon PNG '{p.relative_to(ROOT)}'")
for rel, hn in hediff_refs:
    if hn not in local_def_names:
        err(f"{rel}: unknown hediff '{hn}'")
for rel, tn in thought_refs:
    if tn not in local_def_names:
        err(f"{rel}: unknown thought '{tn}'")
for rel, rn in research_refs:
    if rn not in local_def_names and rn not in mo_defs:
        err(f"{rel}: unknown researchPrerequisite '{rn}'")

# 7. Check EN vs RU Keyed parity
missing_ru = sorted(keyed_en - keyed_ru)
missing_en = sorted(keyed_ru - keyed_en)
for k in missing_ru:
    err(f"Keyed missing in RU: {k}")
for k in missing_en:
    err(f"Keyed missing in EN: {k}")

print(f"\nValidation summary: {len(errors)} error(s), {len(warnings)} warning(s).")
sys.exit(1 if errors else 0)
