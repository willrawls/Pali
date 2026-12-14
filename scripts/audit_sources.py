"""Verify every reviewed canonical English volume is retained in the upload bundle."""
import hashlib,json,zipfile
from pathlib import Path
from scripts.book_sources import english_only

def audit(root):
 manifest=json.loads((root/'manifest.json').read_text(encoding='utf-8'))
 docs=json.loads((root/'artifacts/book-document-manifest.json').read_text(encoding='utf-8'))
 entries=manifest['source_files'];files={m['file']:(root/'upload_sources'/m['file']).read_text(encoding='utf-8') for m in entries}
 assert len(files)<=40 and len(files)==len(list((root/'upload_sources').glob('*.txt')))
 for m in entries:
  assert m['tokens']<2_000_000
  assert hashlib.sha256((root/'upload_sources'/m['file']).read_bytes()).hexdigest()==m['sha256']
 with zipfile.ZipFile(root/'downloads/epitaka-ro_en-md.zip') as archive:
  canonical=[n for n in archive.namelist() if '/Mūla/' in n and n.endswith('.md')]
  mapped={d['reference'].removesuffix(' | AI-ASSISTED ENGLISH'):d for d in docs if d['reference'].endswith(' | AI-ASSISTED ENGLISH')}
  assert set(canonical)==set(mapped) and len(canonical)==65
  for reference in canonical:
   text=english_only(archive.read(reference).decode('utf-8'));record=mapped[reference]
   assert hashlib.sha256(text.encode('utf-8')).hexdigest()==record['sha256']
   assert text in files[record['file']]
   assert not any(line.lstrip().startswith('>') for line in text.split('## Table of Contents',1)[1].splitlines())
 assert len(docs)==65+manifest['human_bilara_texts']+manifest['human_legacy_html_texts']
 assert len(docs)==9229  # Reviewed snapshots: 65 root volumes and 9,164 human documents.
 print(f'Coverage verified: all 65 canonical English volumes; {len(docs)-65:,} human documents; {len(files)} files.')

if __name__=='__main__':audit(Path(__file__).resolve().parents[1])
