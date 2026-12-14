"""Replace generated installer sources without retaining old bilingual files."""
from pathlib import Path
import shutil,uuid

def stage_sources(root,output):
 root=root.resolve();output=output.resolve();artifacts=(root/'artifacts').resolve()
 target=output/'upload_sources';source=root/'upload_sources'
 if not output.is_relative_to(artifacts) or not target.resolve().is_relative_to(artifacts):
  raise ValueError('Installer source target must stay inside project artifacts')
 files=list(source.iterdir())
 if not 1<=len(files)<=40 or any(not p.is_file() or not (p.name=='00_Pali_Source_Guide.txt' or (p.name.startswith('Book_') and p.suffix=='.txt')) for p in files):
  raise ValueError('Only the verified English book bundle can be packaged')
 backup=artifacts/'source-backups'/('payload-'+uuid.uuid4().hex)
 output.mkdir(parents=True,exist_ok=True);backup.parent.mkdir(parents=True,exist_ok=True)
 if target.exists():target.rename(backup)
 try:shutil.copytree(source,target)
 except BaseException:
  # Keep the backup intact for recovery if an incomplete copy remains.
  if backup.exists() and not target.exists():backup.rename(target)
  raise
 print('Staged',len(files),'English source files at',target)

if __name__=='__main__':
 import sys
 stage_sources(Path(__file__).resolve().parents[1],Path(sys.argv[1]))
