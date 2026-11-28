"""Run a local Blender production stage for downloaded team characters.

Usage: python tools/asset-production/run_team_stage.py prepare|rig|finish|verify [slug ...]
Stages are explicit so visual approval can occur between normalization and rigging.
"""
import concurrent.futures, json, pathlib, subprocess, sys

root = pathlib.Path(__file__).resolve().parents[2]
batch = root/'assets/drafts/office-team-blue/v1'
blender = root/'.work/blender/blender-4.5.9-windows-x64/blender.exe'
stage = sys.argv[1]
if stage not in ('prepare','rig','finish','verify'):
    raise SystemExit('Unknown stage: '+stage)
slugs = [a for a in sys.argv[2:] if a!='--drink-only'] or [c['slug'] for c in json.loads((batch/'production.json').read_text())['characters']]
profiles = json.loads((root/'tools/asset-production/team_character_profiles.json').read_text(encoding='utf-8'))

def run(slug):
    if slug not in profiles:
        raise ValueError('Unknown character: '+slug)
    folder = batch/slug
    output = folder/'animated-v1'
    if stage=='prepare':
        args=[folder/'source.glb',folder/'review']
    elif stage=='rig':
        args=[folder/'review/character-normalized.glb',output,slug]
    elif stage=='finish':
        args=[output,slug]
        if '--drink-only' in sys.argv: args.append('--drink-only')
    else:
        args=[output]
    command=[str(blender),'--background','--threads','4','--factory-startup','--python-exit-code','1','--python',str(root/f'tools/asset-production/{stage}_team_character.py'),'--',*map(str,args)]
    with (folder/(stage+'.log')).open('w',encoding='utf-8') as log:
        result=subprocess.run(command,cwd=root,stdout=log,stderr=subprocess.STDOUT)
    print(stage,slug,'OK' if result.returncode==0 else 'FAILED',flush=True)
    return result.returncode==0

with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
    results=list(pool.map(run,slugs))
if not all(results):
    raise SystemExit(1)
