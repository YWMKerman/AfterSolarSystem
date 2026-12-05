from pathlib import Path
import dnfile,json
from dncil.cil.body.reader import read_method_body_from_bytes
base=Path(__file__).parent
p=dnfile.dnPE(str(base/'stage/GameData/AfterSolarSystem/ASS_KSCTerrainRecovery.dll'))
methods={id(i.row):str(t.TypeName)+'::'+str(i.row.Name) for t in p.net.mdtables.TypeDef for i in t.MethodList}
fields={id(i.row):str(t.TypeName)+'::'+str(i.row.Name) for t in p.net.mdtables.TypeDef for i in t.FieldList}
def label(op):
 if not hasattr(op,'value'):return str(op)
 token=op.value;table=token>>24;rid=(token&0xffffff)-1
 if table==0x70:return repr(p.net.user_strings.get(rid+1).value)
 if table==6:return methods[id(p.net.mdtables.MethodDef.rows[rid])]
 if table==4:return fields[id(p.net.mdtables.Field.rows[rid])]
 if table==10:
  r=p.net.mdtables.MemberRef.rows[rid];owner=r.Class.row
  return str(getattr(owner,'TypeName','generic'))+'::'+str(r.Name)
 return str(op)
lines=[];calls=[];writes=[]
for m in p.net.mdtables.MethodDef:
 if not m.Rva:continue
 lines.append('METHOD '+methods[id(m)])
 for i in read_method_body_from_bytes(p.get_data(m.Rva,20000)).instructions:
  name=label(i.operand)
  lines.append(f'{i.offset:04x} {i.opcode.name} {name}')
  if i.opcode.name in ('call','callvirt'):calls.append(name)
  if i.opcode.name in ('stfld','stsfld'):writes.append(name)
(base/'ASS_KSCTerrainRecovery.il.txt').write_text('\n'.join(lines)+'\n')
assert all(x.startswith('KSCTerrainRecovery::') for x in writes),writes
assert calls.count('PQS::RebuildSphere')==1
forbidden=['GetSurfaceHeight','StartSphere','SetOffset','BuildQuad','LoadTexture','SetPosition','set_position','set_localPosition','set_Radius','set_vertices','set_maxLevel']
assert not any(x.split('::')[-1] in forbidden for x in calls),calls
refs=[str(a.Name) for a in p.net.mdtables.AssemblyRef]
assert not any(x in ('0Harmony','Kopernicus','principia','AdvancedPQSTools') for x in refs)
v=json.loads((base/'validation.json').read_text());v['il_audit']={'passed':True,'owned_field_writes_only':True,'terrain_mutation_call_count':1,'references':refs}
(base/'validation.json').write_text(json.dumps(v,indent=2)+'\n')
print(json.dumps(v['il_audit'],indent=2))
