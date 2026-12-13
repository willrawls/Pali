from pathlib import Path
from xml.etree.ElementTree import Element, SubElement, ElementTree, register_namespace
import hashlib
import uuid
root = Path(__file__).resolve().parents[1]
payload = root / 'artifacts' / 'payload'
ns='http://wixtoolset.org/schemas/v4/wxs';register_namespace('',ns)
def e(tag): return '{'+ns+'}'+tag
def ident(prefix,path): return prefix+hashlib.sha256(str(path).encode()).hexdigest()[:24]
wix=Element(e('Wix'));fragment=SubElement(wix,e('Fragment'));dirs={Path('.'): 'INSTALLFOLDER'}
parent=SubElement(fragment,e('DirectoryRef'),Id='INSTALLFOLDER')
def directory(path):
 if path in dirs:return dirs[path]
 directory(path.parent)
 node=parent if path.parent==Path('.') else nodes[path.parent]
 id=ident('D',path);nodes[path]=SubElement(node,e('Directory'),Id=id,Name=path.name);dirs[path]=id;return id
nodes={}
files=sorted(f for f in payload.rglob('*') if f.is_file())
assert files and (payload/'Pali.Desktop.exe').is_file()
for f in files:
 assert not f.name.startswith('.env') and 'openai-key' not in f.name
 directory(f.relative_to(payload).parent)
group=SubElement(fragment,e('ComponentGroup'),Id='Payload')
for f in files:
 rel=f.relative_to(payload)
 if f.name.endswith('.pdb'):continue
 assert not f.name.startswith('.env') and 'openai-key' not in f.name
 component=SubElement(group,e('Component'),Id=ident('C',rel),Directory=dirs[rel.parent],Guid=str(uuid.uuid5(uuid.UUID('a15fbcae-0f11-435a-b9c2-2ca2bb734130'),str(rel))))
 SubElement(component,e('File'),Id=ident('F',rel),Source=str(f))
 SubElement(component,e('RegistryValue'),Root='HKCU',Key='Software\\AlreadyHere\\Pali\\Components',Name=ident('C',rel),Type='integer',Value='1',KeyPath='yes')
cleanup=SubElement(group,e('Component'),Id='DirectoryCleanup',Directory='INSTALLFOLDER',Guid='C74C9000-AE90-4D1E-8933-F52A6EA44E63')
SubElement(cleanup,e('RegistryValue'),Root='HKCU',Key='Software\\AlreadyHere\\Pali',Name='Directories',Type='integer',Value='1',KeyPath='yes')
for id in [*dirs.values(),'Programs']:SubElement(cleanup,e('RemoveFolder'),Id='R'+id,Directory=id,On='uninstall')
ElementTree(wix).write(root/'installer/Pali.Setup/Payload.wxs',encoding='utf-8',xml_declaration=True)
print('Harvested',len(files),'files; no credential files.')
