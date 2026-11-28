"""Apply the shared prop fitting/export to the director's shorter body."""
from pathlib import Path
source=Path(__file__).with_name('finish_team_character.py').read_text(encoding='utf-8')
source=source.replace("slug = sys.argv[sys.argv.index('--')+2]", "slug = 'director'")
source=source.replace("profile = json.loads(Path(__file__).with_name('team_character_profiles.json').read_text(encoding='utf-8'))[slug]", "profile = {'wrist':.41,'restAngle':.20}")
source=source.replace('(palm+Vector((0,-.06,.025)))','(palm+Vector((0,-.14,0)))')
source=source.replace('team_palm_surface_fitted','director_palm_surface_fitted')
exec(compile(source,str(Path(__file__).with_name('finish_team_character.py')),'exec'))
