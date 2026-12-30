"""분석 결과(data.json)의 버전. 올리면 이미 분석한 곡도 다음에 재생할 때 다시 분석한다."""
DATA_VERSION = 2
TURNS = 6  # 변속을 따라가는 방식(turns.py)과 마디 첫 박을 다시 고르는 방식(beats.py의 reseat)의 번호. 다르면 재생할 때 뒤에서 박자만 다시 본다
KICKS = 1  # 킥을 찾는 방식(kicks.py)의 번호
