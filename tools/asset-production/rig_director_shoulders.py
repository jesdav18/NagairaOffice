"""Align the shoulder joints with the corrected jacket silhouette."""
from pathlib import Path
source=Path(__file__).with_name('rig_director_proportional.py').read_text(encoding='utf-8')
source=source.replace("'director-proportional'", "'director-shoulders'")
source=source.replace("'shoulder':.19", "'shoulder':.20")
source=source.replace("exec(compile(source,str(Path(__file__).with_name('rig_team_character.py')),'exec'))", '''
source=source.replace("exec(compile(source,", "source=source.replace('0,1.46)', '0,1.38)')\\nexec(compile(source,")
exec(compile(source,str(Path(__file__).with_name('rig_team_character.py')),'exec'))
''')
source=source.replace('animated-v2/catalog-package.json','animated-v3/catalog-package.json')
exec(compile(source,str(Path(__file__).with_name('rig_director_proportional.py')),'exec'))
