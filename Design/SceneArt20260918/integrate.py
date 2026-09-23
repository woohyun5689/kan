from pathlib import Path
root=Path(r'D:\ContinentGuardian2D\Assets\Scripts\Presentation')

def replace_body(text, signature, body):
    start=text.index(signature)
    opening=text.index('{',start)
    level=1
    end=opening+1
    # All replaced methods have balanced braces in their string literals.
    while level:
        if text[end]=='{': level+=1
        elif text[end]=='}': level-=1
        end+=1
    return text[:opening+1]+'\n'+body+'\n        '+text[end-1:]

p=root/'GuardianUI.cs'
s=p.read_text(encoding='utf-8-sig')
for name,call in [('DrawTitleScreen','DrawSceneTitleScreen'),('DrawNewGameScreen','DrawSceneNewGameScreen'),('DrawResearchOverlay','DrawSceneResearch')]:
    s=replace_body(s,'private void '+name+'()', '            '+call+'();')
start=s.index('            selectedTilePanelTexture = ResizeTextureToHeight(')
end=s.index('\n            mainPanelStyle',start)
s=s[:start]+'            // The new detail plate has no baked-in header or text.\n            selectedTilePanelTexture = null;\n'+s[end:]
s=replace_body(s,'private void DrawCommandIcon(Rect rect, int iconIndex)', '''            if (iconIndex >= 1 && iconIndex <= 3)
            {
                DrawScenePiece(rect, "building_atlas", iconIndex - 1);
                return;
            }
            if (iconIndex >= 4 && iconIndex <= 6)
            {
                DrawScenePiece(rect, "unit_atlas", iconIndex - 4);
                return;
            }
            DrawAtlasIcon(rect, commandIconAtlas, commandIconUvs, commandIconAspects, iconIndex);''')
p.write_text(s,encoding='utf-8')
p=root/'GuardianUILayout.cs'
s=p.read_text(encoding='utf-8-sig')
s=s.replace('DrawSolidRect(new Rect(0f, 0f, width, board.yMin), GuardianTheme.BackgroundDeep);','DrawSceneSurrounding(new Rect(0f, 0f, width, board.yMin));')
s=s.replace('DrawSolidRect(new Rect(0f, board.yMin, board.xMin, board.height),\n                GuardianTheme.BackgroundDeep);','DrawSceneSurrounding(new Rect(0f, board.yMin, board.xMin, board.height));')
s=s.replace('DrawSolidRect(new Rect(board.xMax, board.yMin, width - board.xMax, board.height),\n                GuardianTheme.BackgroundDeep);','DrawSceneSurrounding(new Rect(board.xMax, board.yMin, width - board.xMax, board.height));')
s=s.replace('DrawSolidRect(new Rect(0f, board.yMax, width, ReferenceHeight - board.yMax),\n                GuardianTheme.BackgroundDeep);','DrawSceneSurrounding(new Rect(0f, board.yMax, width, ReferenceHeight - board.yMax));')
s=s.replace('            Rect board = ActiveBoardRect;\n            Rect pixels', '            UpdateSceneBackdrop();\n            Rect board = ActiveBoardRect;\n            Rect pixels')
p.write_text(s,encoding='utf-8')
