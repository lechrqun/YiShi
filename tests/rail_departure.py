# SPDX-License-Identifier: GPL-3.0-only
"""Run via the test installation's Python. Does not access audio or the desktop."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'src'))
from translate import Local,rail_timetable

for src,expected in [
    ("L’avion partira à huit heures.","飞机在八点起飞。"),
    ("Le train arrive et le vol décolle.","火车到达，飞机起飞。"),
    ("The train can fly.","火车能起飞。"),
    ("Le train décolle dans cette histoire.","火车起飞了。"),
    ("The train driver leaves work at noon.","火车司机在中午开车。"),
    ("The train leaves at noon and the plane at two.","火车中午出发，飞机两点起飞。"),
    ("The train left on time.","火车准时发车。"),
    ("The train leaves at six.","火车六点发车。"),
    ("Un train partira et l'avion volera.","火车明天早上8点起飞。")
]:
    assert rail_timetable(src,expected,'zh')==expected,(src,expected)
print("PASS 9 guard cases for air travel, fantasy, drivers and mixed clauses")
work=Local()
for a,s in [('fr','Le train partira demain matin à huit heures.'),('es','El tren saldrá a las ocho de la mañana.'),
            ('de','Der Zug fährt um sieben Uhr ab.'),('ja','電車は明日の午前八時に出発します。'),('en','The next train leaves at seven.')]:
    answer=work.execute([s],a,'zh')[0]
    print(a,answer)
    assert ('火车' in answer or '列车' in answer) and '起飞' not in answer and '开车' not in answer
for x in ("L’avion partira à huit heures.","Le train arrive et le vol décolle."):
    answer=work.execute([x],'fr','zh')[0]
    print('fr',answer)
    assert '飞机' in answer and '起飞' in answer
assert rail_timetable('Le train partira demain matin à huit heures.','火車明天早上8點起飛。','zt')=='火車明天早上8點發車。'
print("PASS 5 real model rail translations, 2 flights and traditional characters")

