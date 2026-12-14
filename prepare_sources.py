from pathlib import Path
import zipfile,json,re,hashlib,collections,html
from html.parser import HTMLParser
BASE=Path(__file__).parent
OUT=BASE/'upload_sources'
OUT.mkdir(exist_ok=True)
manifest=[]
def natural(s): return [int(t) if t.isdigit() else t.lower() for t in re.split(r'(\d+)',s)]
from scripts.book_sources import collect, write_bundle
book_documents = collections.defaultdict(list)
def emit(prefix, docs, header, limit=None):
    collect(book_documents, docs, prefix.startswith('Bilingual_'))
# Canon only: exclude Atthakatha, Tika, and other noncanonical books.
z=zipfile.ZipFile(BASE/'downloads'/'epitaka-ro_en-md.zip')
canon=[n for n in z.namelist() if '/Mūla/' in n and n.endswith('.md')]
assert len(canon)==65
for basket in ['Vinaya','Sutta','Abhidhamma']:
    ns=sorted([n for n in canon if '/'+basket+' Piṭaka/' in n],key=natural)
    emit('Bilingual_Pali-English_AI-assisted_'+basket,[(n,z.read(n).decode('utf-8')) for n in ns],
         'PALI CANON — ORIGINAL PALI AND AI-ASSISTED ENGLISH — '+basket+'\nSource: E-Pitaka https://epitaka.org/en/download (ro_en-md.zip).\nEnglish is AI-assisted, a research aid, not an authoritative human translation.\nOriginal Pali follows VRI / Sixth Council edition; Pali lines are blockquotes in source Markdown.\nLicense: Pali public domain; English CC BY 4.0, attributed to E-Pitaka https://epitaka.org/about .\nOnly Mula (root canon); commentaries and subcommentaries excluded.\nOriginal book metadata, section headings, page markers, and footnotes retained.\n')
# Independent human English translations, retaining every available translator.
b=zipfile.ZipFile(BASE/'downloads'/'bilara-data.zip')
eng=collections.defaultdict(list); seen=set()
for n in sorted(b.namelist(),key=natural):
    m=re.search(r'/translation/en/([^/]+)/(sutta|vinaya|abhidhamma)/(.*)',n)
    if not m or not n.endswith('.json'):continue
    author,basket,tail=m.groups();uid=tail.split('/')[-1].split('_')[0]
    data=json.loads(b.read(n));text='\n'.join(f'[{k}] {v}' for k,v in data.items())
    eng[basket].append((f'{uid} | {author} | https://suttacentral.net/{uid}/en/{author}',text));seen.add((uid,author))
class Extract(HTMLParser):
    def __init__(self):super().__init__();self.buf=[];self.skip=0
    def handle_starttag(self,t,a):
        if t in ('script','style','head'):self.skip+=1
        if t in ('p','h1','h2','h3','h4','li','br','section','div'):self.buf.append('\n')
    def handle_endtag(self,t):
        if t in ('script','style','head'):self.skip=max(0,self.skip-1)
        if t in ('p','h1','h2','h3','h4','li','section','div'):self.buf.append('\n')
    def handle_data(self,d):
        if not self.skip:self.buf.append(d)
s=zipfile.ZipFile(BASE/'downloads'/'sc-data.zip')
legacy_count=0
for n in sorted(s.namelist(),key=natural):
    if '/html_text/en/pli/' not in n or not n.endswith('.html'):continue
    tail=n.split('/html_text/en/pli/')[1];basket=tail.split('/')[0];uid=Path(tail).stem
    raw=s.read(n).decode('utf-8');a=re.search(r"<meta[^>]*name=['\"]author['\"][^>]*content=['\"]([^'\"]+)",raw)
    author=a.group(1) if a else 'Author not identified in HTML; see original source path'
    path_author=Path(tail).parent.name
    if (uid,path_author) in seen:continue
    ex=Extract();ex.feed(raw);text=re.sub(r'\n[ \t]*\n(?:[ \t]*\n)+','\n\n',''.join(ex.buf)).strip()
    eng[basket].append((f'{uid} | {author} | source path: {tail} | https://suttacentral.net/{uid}',text));legacy_count+=1
for basket,docs in eng.items():
    emit('Human_English_SuttaCentral_'+basket,docs,'PALI CANON — HUMAN ENGLISH TRANSLATIONS AVAILABLE ON SUTTACENTRAL — '+basket+'\nSuttaCentral https://suttacentral.net . Independent alternatives, not a single complete English edition.\nTranslator, canonical identifier, and source URL/path accompany each text.\nBilara snapshot b2eb2fba421f5c6f9b14199af15a7460963bb433; legacy snapshot 23faa2d0b212c8825e9dd6854556e02afe064a53.\nBilara translations CC0; legacy source notices/credits retained in text where present; consult original for individual licensing.\n')
# Original Pali archives remain preserved locally, outside the English-only bundle.
pali=[n for n in b.namelist() if '/root/pli/ms/' in n and n.endswith('.json')]
manifest = write_bundle(BASE, book_documents)
report={'epitaka_root_books':len(canon),'original_pali_segment_files':len(pali),'human_bilara_texts':len(seen),'human_legacy_html_texts':legacy_count,'source_files':manifest}
(BASE/'manifest.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({k:v for k,v in report.items() if k!='source_files'}))
for x in manifest:print(x['file'], x['bytes'], x['tokens'])
print('UPLOAD FILE COUNT',len(manifest))
