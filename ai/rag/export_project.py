import json,re
from pathlib import Path
root=Path(__file__).resolve().parents[2]
import os
os.chdir(root)
def write(path,obj):
 p=root/path;p.parent.mkdir(parents=True,exist_ok=True);p.write_text(json.dumps(obj,ensure_ascii=False,indent=2),encoding='utf8')
# Resolve actual asset GUIDs rather than invented stats.
guidmap={}
for meta in Path('Assets').rglob('*.meta'):
 t=meta.read_text(encoding='utf8',errors='ignore');m=re.search(r'^guid: (\w+)',t,re.M)
 if m:guidmap[m[1]]=Path(str(meta)[:-5])
def value(text,key,default=None):
 m=re.search(r'^  '+key+r': ([^\r\n]+)',text,re.M);return m.group(1) if m else default
records=[]
for path in Path('Assets/Data/Units').glob('*.asset'):
 t=path.read_text();name=value(t,'unitName');match=re.search(r'unitPrefab: .*guid: (\w+)',t)
 prefab=guidmap[match[1]];p=prefab.read_text(encoding='utf8',errors='ignore')
 combat_guid=re.search(r'^guid: (\w+)',Path('Assets/Scripts/Combat/'+('RangedCombat' if name=='Archer' else 'UnitCombat')+'.cs.meta').read_text(),re.M)[1]
 combat=next((block for block in p.split('--- !u!') if 'guid: '+combat_guid in block),'')
 stats={k:value(p,k,'not serialized here') for k in ['maxHealth','m_Speed']}
 stats.update({k:value(combat,k,'no attack component') for k in ['attackDamage','attackRange','attackCooldown']})
 cost=['Wood','Stone','Gold','Food'][int(value(t,'costType'))]
 text=f"{name}: cost {value(t,'costAmount')} {cost}, production time {value(t,'productionTime')} seconds, population 1, trained at {'Town Center' if name in ['Worker','Builder'] else 'Barracks'}. Actual serialized stats: {stats}. "
 text+= {'Worker':'Gathers resources and automatically credits the owner economy at the node; no physical carry/deposit trip is implemented.','Builder':'Constructs House, adding 5 capacity when completed.','Soldier':'Melee fighter; 25% bonus damage against Archer at close range.','Archer':'Ranged support, vulnerable to Soldier closing the distance.'}[name]
 records.append({'source_id':'unit_'+name.lower()+'_v1','origin':str(path).replace('\\','/')+'; '+str(prefab).replace('\\','/'),'text':text})
write('ai/rag/knowledge/units.json',records)
records=[]
for name in ['NetworkStronghold','NetworkTownCenter','NetworkBarracks','NetworkHouse']:
 p=Path('Assets/Prefabs/MultiplayerBuildings')/(name+'.prefab');t=p.read_text(encoding='utf8')
 records.append({'source_id':'building_'+name.lower()+'_v1','origin':str(p).replace('\\','/'),'text':f"{name}: buildingName={value(t,'buildingName')}, cost={value(t,'buildCost')} {value(t,'costType')}, maxHealth={value(t,'maxHealth')}. "+('House is the only runtime constructible building and grants +5 population capacity after completion.' if name=='NetworkHouse' else 'Existing player-owned base structure; production requires the correct owner and a built building.')})
write('ai/rag/knowledge/buildings.json',records)
up=next(p for p in Path('Assets').rglob('*.asset') if 'StrongholdUpgradeCosts' in p.name);t=up.read_text()
write('ai/rag/knowledge/technologies.json',[{'source_id':'progression_stronghold_v1','origin':str(up).replace('\\','/'),'text':'Stronghold upgrade cost maliyet yukselme progression: Levels 1–3 expand base boundaries, fence layout and sight. No separate research technologies exist. Actual serialized costs: '+t[t.find('  level2Cost:'):]}])
rules=[('population','Population includes living and queued/reserved units. House adds 5 capacity after construction; normal production spends resources and reserves 1 per unit.'),('fog','Own units/buildings reveal circular sight on the same per-player FogGrid. AI only receives currently visible enemies. Exploration memory alone is not current visibility.'),('patrol','At least 10 living Soldiers are required for automatic Stronghold patrol. Existing manual commands temporarily override patrol. Patrol duty count is Host local.'),('resources','Worker harvests Wood Stone Gold Food from a node; authoritative Harvest immediately deposits credits into the owner wallet. Physical carrying and a delivery trip are not implemented.'),('victory','A player loses when all three core structures Stronghold, Town Center and Barracks have been destroyed. Destroying only Stronghold is insufficient.'),('counter','Soldier deals 25 percent more melee damage to Archer. Archer has ranged advantage but is vulnerable when melee closes.'),('formation','Group movement uses FormationManager grid slots with NavMesh projection and nearest-unit assignment.'),('approval','AI cannot use demo APIs. Every effective action requires player Approve then current Host validation. Reject has no gameplay effect.'),('strategy','Defense: compare your own army with currently visible enemies, economy and production capacity before deciding training versus upgrading. Never infer hidden enemy composition.')]
write('ai/rag/knowledge/rules.json',[{'source_id':'rule_'+key+'_v1','origin':'Assets/Scripts (see requirements matrix)','text':text} for key,text in rules])
