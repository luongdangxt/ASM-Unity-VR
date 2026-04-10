import json, os, glob

base = r'd:\GIT\Doantotnghiep2026\Test-AI-for-Do-An\testAI\Assets\Resources\Story'

# Node IDs cần tag phone
phone_ids = {'scene1_hung_msg', 'scene1_dat_reply', 'scene1_hung_confirm'}

# Text keys cần tag notification
notification_text_keys = {'narrator_routeA_warning', 'narrator_routeB_kidnapped'}

for json_path in glob.glob(os.path.join(base, '**', '*.json'), recursive=True):
    # Bỏ qua file Localization
    if 'Localization' in json_path:
        continue
    
    with open(json_path, 'r', encoding='utf-8') as f:
        data = json.load(f)
    
    if 'nodes' not in data:
        continue
    
    changed = False
    for node_id, node in data['nodes'].items():
        # Phone tag
        if node_id in phone_ids:
            node['ui_tag'] = 'phone'
            print(f'{os.path.basename(json_path)}: {node_id} -> phone')
            changed = True
        # Notification tag
        elif node.get('text_key') in notification_text_keys:
            node['ui_tag'] = 'notification'
            print(f'{os.path.basename(json_path)}: {node_id} -> notification')
            changed = True
    
    if changed:
        with open(json_path, 'w', encoding='utf-8') as f:
            json.dump(data, f, ensure_ascii=False, indent=4)

print('\nDone!')
