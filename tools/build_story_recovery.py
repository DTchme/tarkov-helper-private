"""Export the verified pre-update rows for the six missing story chapters."""
import json
import pathlib
import sqlite3
import sys


chapters = {
    'Accidental Witness': (366090, 20), 'Blue Fire': (366089, 10),
    'Falling Skies': (366093, 17), 'The Labyrinth (story chapter)': (366094, 6),
    'The Unheard': (366096, 28), 'They Are Already Here': (366097, 30),
}
source, output = map(pathlib.Path, sys.argv[1:])
with sqlite3.connect(source.resolve().as_uri() + '?mode=ro', uri=True) as db:
    db.row_factory = sqlite3.Row
    assert db.execute('pragma quick_check').fetchone()[0] == 'ok'
    result = []
    for title, (revision, size) in chapters.items():
        quests = list(db.execute('select * from Quests where NameEN=?', (title,)))
        assert len(quests) == 1 and quests[0]['BsgId'] is None, title
        quest = dict(quests[0])
        sync = dict(db.execute('select * from WikiQuestSyncState where PageTitle=?', (title,)).fetchone())
        assert sync['RevisionId'] == revision, (title, sync)
        def rows(table, order):
            return [dict(r) for r in db.execute(f'select * from {table} where QuestId=? order by {order}', (quest['Id'],))]
        objectives = rows('QuestObjectives', 'SortOrder,Id')
        assert len(objectives) == size, title
        result.append({'Quest': quest, 'Objectives': objectives, 'Items': rows('QuestRequiredItems', 'SortOrder,Id'),
                       'Metadata': rows('WikiQuestMetadata', 'QuestId'), 'Revision': sync})
output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
