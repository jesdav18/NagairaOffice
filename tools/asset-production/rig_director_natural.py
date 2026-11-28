"""Rig the relaxed shoulders and balanced upper-body silhouette."""
from pathlib import Path
source=Path(__file__).with_name('rig_director_proportional.py').read_text(encoding='utf-8')
source=source.replace("'director-proportional'", "'director-natural'")
source=source.replace("'shoulder':.19", "'shoulder':.225").replace("'elbow':.27", "'elbow':.30")
source=source.replace("exec(compile(source,str(Path(__file__).with_name('rig_team_character.py')),'exec'))", '''
source=source.replace("exec(compile(source,", "source=source.replace('0,1.46)', '0,1.415)')\\nexec(compile(source,")
exec(compile(source,str(Path(__file__).with_name('rig_team_character.py')),'exec'))
''')
source=source.replace('animated-v2/catalog-package.json','animated-v4/catalog-package.json')
exec(compile(source,str(Path(__file__).with_name('rig_director_proportional.py')),'exec'))
package['resources'][0]['source']='tools/asset-production/rig_director_natural.py'
(out/'catalog-package.json').write_text(json.dumps(package,ensure_ascii=False,indent=2),encoding='utf-8')
