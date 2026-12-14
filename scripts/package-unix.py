from pathlib import Path
import os,sys,shutil,subprocess,json
from stage_sources import stage_sources
root=Path(__file__).resolve().parents[1]
rid=sys.argv[1];version=sys.argv[2] if len(sys.argv)>2 else '0.2.1'
out=root/'artifacts'/'unix'/rid
out.mkdir(parents=True,exist_ok=True)
subprocess.run(['dotnet','publish',str(root/'src/Pali.CrossPlatform/Pali.CrossPlatform.csproj'),'-c','Release','-r',rid,'--self-contained','true','-o',str(out)],check=True)
stage_sources(root,out)
(out/'Pali.installed').write_text(version,encoding='utf-8')
exe=out/'Pali.CrossPlatform';exe.chmod(0o755)
installers=root/'artifacts'/'installers';installers.mkdir(parents=True,exist_ok=True)
if rid.startswith('osx'):
 app=root/'artifacts'/'mac-root'/'Pali.app';content=app/'Contents';mac=content/'MacOS';mac.mkdir(parents=True,exist_ok=True)
 shutil.copytree(out,mac,dirs_exist_ok=True,ignore=shutil.ignore_patterns('upload_sources'));stage_sources(root,mac)
 import plistlib
 with (content/'Info.plist').open('wb') as f:plistlib.dump({'CFBundleName':'Pali','CFBundleDisplayName':'Walk the path â€” Pali','CFBundleIdentifier':'training.alreadyhere.pali','CFBundleVersion':version,'CFBundleShortVersionString':version,'CFBundleExecutable':'Pali.CrossPlatform','CFBundlePackageType':'APPL','LSMinimumSystemVersion':'12.0','NSHighResolutionCapable':True},f)
 # Unsigned/not notarized unless a release maintainer supplies an Apple Developer identity.
 subprocess.run(['pkgbuild','--root',str(app.parent),'--identifier','training.alreadyhere.pali','--version',version,'--install-location','/Applications',str(installers/('Pali-macOS-'+('arm64' if rid.endswith('arm64') else 'x64')+'.pkg'))],check=True)
else:
 stage=root/'artifacts'/'deb-root';target=stage/'opt'/'pali';target.parent.mkdir(parents=True,exist_ok=True);shutil.copytree(out,target,dirs_exist_ok=True,ignore=shutil.ignore_patterns('upload_sources'));stage_sources(root,target)
 desktop=stage/'usr/share/applications';desktop.mkdir(parents=True,exist_ok=True)
 (desktop/'pali.desktop').write_text('[Desktop Entry]\nType=Application\nName=Walk the path â€” Pali\nExec=/opt/pali/Pali.CrossPlatform\nTerminal=false\nCategories=Education;\n',encoding='utf-8')
 control=stage/'DEBIAN';control.mkdir(exist_ok=True)
 (control/'control').write_text(f'Package: pali-walk-the-path\nVersion: {version}\nArchitecture: amd64\nMaintainer: Already Here\nDepends: libice6, libsm6, libfontconfig1, libx11-6, libxcb1, libxkbcommon0, libgl1, libicu74 | libicu72 | libicu70\nDescription: A quiet Theravada practice companion using your OpenAI API key\n',encoding='utf-8')
 subprocess.run(['dpkg-deb','--build','--root-owner-group',str(stage),str(installers/'Pali-Linux-x64.deb')],check=True)
 subprocess.run(['tar','-C',str(out),'-czf',str(installers/'Pali-Linux-x64.tar.gz'),'.'],check=True)
