"""Use the standard office skeleton for the director's revised adult proportions."""
from pathlib import Path
source=Path(__file__).with_name('rig_team_character.py').read_text(encoding='utf-8')
source=source.replace("slug = sys.argv[sys.argv.index('--')+3]", "slug = 'director-proportional'")
source=source.replace("profile = json.loads(Path(__file__).with_name('team_character_profiles.json').read_text(encoding='utf-8'))[slug]", "profile = {'name':'Director','shoulder':.19,'elbow':.27,'wrist':.34,'hand':.37,'leg':.123,'body':.19,'restAngle':.20}")
source=source.replace("exec(compile(source,", "source=source.replace('exec(animation)', \"animation=animation.replace('else -.65','else -.35').replace('-1.9-.12*wave','-1.4-.08*wave');exec(animation)\")\nexec(compile(source,")
exec(compile(source,str(Path(__file__).with_name('rig_team_character.py')),'exec'))
entry=package['resources'][0]
entry['name']='Director'
entry['source']='tools/asset-production/rig_director_proportional.py'
entry['replacesCatalogVersionId']=json.loads(Path('assets/drafts/office-director/v1/animated-v2/catalog-package.json').read_text(encoding='utf-8'))['resources'][0]['catalogVersionId']
(out/'catalog-package.json').write_text(json.dumps(package,ensure_ascii=False,indent=2),encoding='utf-8')
