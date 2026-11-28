"""Finish a team rig and render its four review poses using shared exporter."""
import json, sys
from pathlib import Path

slug = sys.argv[sys.argv.index('--')+2]
profile = json.loads(Path(__file__).with_name('team_character_profiles.json').read_text(encoding='utf-8'))[slug]
source = Path(__file__).with_name('finish_headband_character.py').read_text(encoding='utf-8')
source = source.replace("['Personaje vincha blanca']", "['Personaje equipo']")
source = source.replace('Vector((.13, -.05, 0))', f"Vector(({profile['wrist']-.36}, -.05, 0))")
source = source.replace('sign*.35', "sign*"+str(profile['restAngle']))
source = source.replace('headband_cup_contact_fitted', 'team_palm_surface_fitted')
source = source.replace("    bone = rig.pose.bones['prop.cup']", """
    evaluated_body = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
    hand_group = mesh.vertex_groups['hand.R'].index
    hand_points = [mesh.matrix_world @ evaluated_body.data.vertices[v.index].co for v in mesh.data.vertices
                   if any(g.group == hand_group and g.weight > .75 for g in v.groups)]
    palm = sum(hand_points, Vector())/len(hand_points)
    bone = rig.pose.bones['prop.cup']
""")
source = source.replace('Vector((.12, -.36, 1.46))', '(palm+Vector((0,-.06,.025)))')
source = source.replace('scene.render.resolution_x = 650', 'scene.render.resolution_x = 520')
source = source.replace('scene.render.resolution_y = 750', 'scene.render.resolution_y = 600')
exec(compile(source, str(Path(__file__).with_name('finish_headband_character.py')), 'exec'))
sys.path.insert(0,str(Path(__file__).parent))
from trim_glb_image_padding import trim
trim(out/'office-agent.glb')
