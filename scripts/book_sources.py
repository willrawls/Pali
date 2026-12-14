"""Book-based lossless sources shared by ChatGPT uploads and desktop retrieval."""
from pathlib import Path
from collections import defaultdict
import hashlib, json, re, shutil, unicodedata, uuid

TOKEN_LIMIT = 1_800_000  # Leave headroom below ChatGPT's two-million-token limit.
FILE_LIMIT = 40
AI_LABEL = 'AI-ASSISTED ENGLISH'

KH_BOOKS = {
 'khuddakapatha':'Khuddakapatha', 'dhammapada':'Dhammapada', 'udana':'Udana',
 'itivuttaka':'Itivuttaka', 'sutta_nipata':'Suttanipata', 'vimanavatthu':'Vimanavatthu',
 'petavatthu':'Petavatthu', 'theragatha':'Theragatha', 'therigatha':'Therigatha',
 'jataka':'Jataka', 'mahaniddesapali':'Niddesa', 'culaniddesapali':'Niddesa',
 'patisambhidamaggapali':'Patisambhidamagga', 'apadana':'Apadana',
 'buddhavamsa':'Buddhavamsa', 'cariyapitaka':'Cariyapitaka',
 'nettippakaranapali':'Nettippakarana', 'petakopadesapali':'Petakopadesa', 'milindapanha':'Milindapanha'
}
HUMAN_BOOKS = dict(zip(
 ['kp','dhp','ud','iti','snp','vv','pv','thag','thig','ja','mnd','cnd','ps','tha-ap','thi-ap','bv','cp','ne','pe','mil'],
 ['Khuddakapatha','Dhammapada','Udana','Itivuttaka','Suttanipata','Vimanavatthu','Petavatthu','Theragatha','Therigatha','Jataka','Niddesa','Niddesa','Patisambhidamagga','Apadana','Apadana','Buddhavamsa','Cariyapitaka','Nettippakarana','Petakopadesa','Milindapanha']))
ABHI = dict(zip(['ds','vb','dt','pp','kv','ya','patthana'],['Dhammasangani','Vibhanga','Dhatukatha','Puggalapannatti','Kathavatthu','Yamaka','Patthana']))

def ascii_name(value):
 return ''.join(c for c in unicodedata.normalize('NFD',value) if not unicodedata.combining(c)).lower()

def ep_book(ref):
 tail=ref.split('/Mūla/',1)[1];parts=tail.split('/');basket=parts[0]
 if basket=='Vinaya Piṭaka':
  name=ascii_name(parts[-1])
  if name.startswith(('parajika','pacittiya','bhikkhupatimokkha')):return '01_Vinaya_BhikkhuVibhanga'
  if name.startswith('bhikkhuni'):return '02_Vinaya_BhikkhuniVibhanga'
  if name.startswith(('mahavagga','culavagga')):return '03_Vinaya_Khandhaka'
  if name.startswith('parivara'):return '04_Vinaya_Parivara'
 elif basket=='Abhidhamma Piṭaka':
  name=ascii_name(parts[1]).replace('pali','').split('-')[0]
  for book in ABHI.values():
   if name==book.lower():return '30_Abhidhamma_'+book
 else:
  nikaya=ascii_name(parts[1])
  for name,code in [('digha','10_DighaNikaya'),('majjhima','11_MajjhimaNikaya'),('samyutta','12_SamyuttaNikaya'),('anguttara','13_AnguttaraNikaya')]:
   if nikaya.startswith(name):return code
  if nikaya=='khuddaka nikaya':return '20_Khuddaka_'+KH_BOOKS[ascii_name(parts[2])]
 raise ValueError('Unmapped canonical book: '+ref)

def human_book(ref):
 uid=ref.split('|',1)[0].strip()
 if uid.startswith('pli-tv-'):
  if uid.startswith('pli-tv-kd'):return '03_Vinaya_Khandhaka'
  if uid.startswith('pli-tv-pvr'):return '04_Vinaya_Parivara'
  if uid.startswith('pli-tv-bu'):return '01_Vinaya_BhikkhuVibhanga'
  if uid.startswith('pli-tv-bi'):return '02_Vinaya_BhikkhuniVibhanga'
 prefix=re.split(r'\d',uid)[0]
 for name,key in [('dn','10_DighaNikaya'),('mn','11_MajjhimaNikaya'),('sn','12_SamyuttaNikaya'),('an','13_AnguttaraNikaya')]:
  if prefix==name:return key
 if prefix in HUMAN_BOOKS:return '20_Khuddaka_'+HUMAN_BOOKS[prefix]
 if prefix in ABHI:return '30_Abhidhamma_'+ABHI[prefix]
 # Preserve the earlier bundle's comparative (non-Pali) texts, labeled as such.
 if prefix=='ma':return '11_MajjhimaNikaya'
 if prefix=='sa':return '12_SamyuttaNikaya'
 if prefix=='pdhp':return '20_Khuddaka_Dhammapada'
 raise ValueError('Unmapped translation: '+ref)

def english_only(text):
 # In this edition, root Pali is rendered as Markdown blockquotes. Preserve
 # the English book description before the TOC; remove quoted Pali thereafter.
 lines=[];body=False
 for line in text.splitlines(keepends=True):
  if line.startswith('## Table of Contents'):body=True
  if body and line.lstrip().startswith('>'):continue
  lines.append(line)
 result=''.join(lines)
 if result==text:raise ValueError('No Pali blockquotes removed; review upstream format')
 return result

def collect(groups, docs, ai):
 for ref,body in docs:
  key=ep_book(ref) if ai else human_book(ref)
  if ai:body=english_only(body)
  label=AI_LABEL if ai else ('HUMAN ENGLISH COMPARATIVE NON-PALI PARALLEL' if re.match(r'^(?:ma|sa|pdhp)\d',ref) else 'HUMAN ENGLISH')
  reference=ref+' | '+label
  groups[key].append((reference,body))

def pack(docs, count, limit=TOKEN_LIMIT):
 """Never cut a source document: its book/translator marker stays with it."""
 parts=[];part=[];tokens=0
 for reference,body in docs:
  entry='\n\n===== '+reference+' =====\n\n'+body
  size=count(entry)
  if size>limit:raise ValueError('A source document exceeds the per-file token budget: '+reference)
  if part and tokens+size>limit:parts.append(part);part=[];tokens=0
  part.append((reference,body,entry));tokens+=size
 if part:parts.append(part)
 return parts

def write_bundle(root, groups):
 import tiktoken
 encodings=[tiktoken.get_encoding(n) for n in ['cl100k_base','o200k_base']]
 cache={}
 def count(text):
  digest=hashlib.sha256(text.encode('utf-8')).digest()
  if digest not in cache:cache[digest]=max(len(e.encode(text,disallowed_special=())) for e in encodings)
  return cache[digest]
 # Reserve room for headers; actual final file counts are checked again below.
 packed={k:pack(v,count,TOKEN_LIMIT-10000) for k,v in sorted(groups.items())}
 print('Initial book-based file count:',sum(map(len,packed.values()))+1,flush=True)
 # Only coalesce related small Khuddaka books if needed to retain all translations.
 for names,title in [(['Khuddakapatha','Dhammapada','Udana','Itivuttaka','Suttanipata'],'EarlyShortBooks'),(['Buddhavamsa','Cariyapitaka'],'Buddhavamsa_Cariyapitaka')]:
  if sum(map(len,packed.values()))+1<=FILE_LIMIT:break
  keys=['20_Khuddaka_'+name for name in names]
  docs=[doc for k in keys for doc in groups[k]]
  joined=pack(docs,count,TOKEN_LIMIT-10000)
  if len(joined)<sum(len(packed[k]) for k in keys):
   for k in keys:del packed[k]
   packed['20_Khuddaka_'+title]=joined
 if sum(map(len,packed.values()))+1>FILE_LIMIT:raise ValueError('Canon requires more than 40 sources; no existing files changed.')
 stage=root/'artifacts'/('book-sources-'+uuid.uuid4().hex);stage.mkdir(parents=True)
 manifest=[];document_manifest=[]
 header='PALI CANON — BOOK-BASED ENGLISH SOURCES\nE-Pitaka complete AI-assisted English; independent human translations from SuttaCentral. Original Pali body text omitted.\nEach ===== marker identifies the original source, translator, and translation kind.\nAI-assisted English is not an authoritative human translation. Comparative non-Pali parallels are explicitly labeled.\nE-Pitaka: English CC BY 4.0, https://epitaka.org/about .\nSuttaCentral: Bilara CC0; legacy credits/notices preserved; consult original source for licensing.\n'
 for key,parts in sorted(packed.items()):
  for i,docs in enumerate(parts,1):
   filename=f'Book_{key}_{i:02d}-of-{len(parts):02d}.txt'
   data=header+f'Book collection: {key}\nPart {i} of {len(parts)}. Sources remain whole within each part.\n'+''.join(doc[2] for doc in docs)
   raw=data.encode('utf-8');tokens=count(data)
   assert tokens<2_000_000 and len(raw)<512*1024*1024
   (stage/filename).write_bytes(raw)
   manifest.append(dict(file=filename,bytes=len(raw),tokens=tokens,sha256=hashlib.sha256(raw).hexdigest(),sources=[doc[0] for doc in docs]))
   document_manifest.extend(dict(reference=ref,sha256=hashlib.sha256(body.encode('utf-8')).hexdigest(),characters=len(body),file=filename) for ref,body,_ in docs)
 guide=(root/'docs/source-guide.txt').read_text(encoding='utf-8')+'\nBOOK-BASED UPLOAD INVENTORY\n'+f'{len(manifest)+1} total files including this guide. Upload all files from upload_sources.\n'+'\n'.join(f"{m['file']} | {len(m['sources'])} source documents | {m['tokens']:,} tokens (maximum of cl100k_base/o200k_base)" for m in manifest)+'\n'
 name='00_Pali_Source_Guide.txt';raw=guide.encode('utf-8');(stage/name).write_bytes(raw)
 manifest.insert(0,dict(file=name,bytes=len(raw),tokens=count(guide),sha256=hashlib.sha256(raw).hexdigest(),sources=[]))
 assert len(document_manifest)==sum(map(len,groups.values()))
 (root/'artifacts/book-document-manifest.json').write_text(json.dumps(document_manifest,ensure_ascii=False,indent=2),encoding='utf-8')
 output=root/'upload_sources';backup=root/'artifacts/source-backups'/uuid.uuid4().hex
 # Verify the absolute recursive move targets stay inside this project before moving.
 for path in [stage,output,backup]:assert path.resolve().is_relative_to(root.resolve())
 backup.parent.mkdir(parents=True,exist_ok=True)
 if output.exists():output.rename(backup)
 try:stage.rename(output)
 except BaseException:
  if backup.exists():backup.rename(output)
  raise
 print('Preserved previous sources at',backup,flush=True)
 return manifest
