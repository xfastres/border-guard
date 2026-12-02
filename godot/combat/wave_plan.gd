extends RefCounted

const Data = preload("combat_data.gd")
const MASK = 0xffffffff
var rng_state: int
var queue: Array = []
var duration: float
var encounter: Dictionary = {}
var phase: Dictionary
var _sides: Array
var _mix: Dictionary
var _scale: float
var _pack_bonus: int
var _offset: float
var _jitter: float

# Keep the unsigned 32-bit operations of src/core/rng.js inside Godot's int64.
func roll() -> float:
	rng_state = (rng_state + 0x6D2B79F5) & MASK
	var t := ((rng_state ^ (rng_state >> 15)) * (1 | rng_state)) & MASK
	t = ((t + (((t ^ (t >> 7)) * (61 | t)) & MASK)) ^ t) & MASK
	return float((t ^ (t >> 14)) & MASK) / 4294967296.0

func _mob(heavy: bool) -> String:
	var value := roll()
	var choices: Array = _mix.get("heavy", _mix.normal) if heavy else _mix.normal
	for choice in choices:
		if value < choice[1]:
			return choice[0]
	return choices.back()[0]

func _packs(count: int, start: float, end: float, pack: int, heavy: bool) -> void:
	var size := maxi(1, pack + _pack_bonus)
	var i := 0
	while i < count:
		var n := mini(size, count - i)
		var frac := 0.5 if count <= size else float(i) / count
		var at := start + frac * (end - start) + roll() * _jitter
		var side: String = _sides[floori(roll() * _sides.size())]
		for k in n:
			queue.append({"at": at + k * _offset, "side": side, "kind": _mob(heavy), "scale": _scale})
		i += n

func build(w: int, seed_value: int, theme: String = "mobile_rush") -> void:
	rng_state = seed_value & MASK
	queue.clear()
	encounter = {}
	var cfg := Data.WAVE
	for p in cfg.phases:
		if w >= p.from and w <= p.to:
			phase = p
			break
	for m in cfg.mobMix:
		if w <= m.to:
			_mix = m
			break
	if w == 21:
		encounter = cfg.w21ShowcaseMix
	elif w >= 22 and w <= 24:
		encounter = cfg.w22To24Themes.get(theme, cfg.w22To24Themes.mobile_rush).waves[str(w)]
	elif w >= 25 and w <= 28:
		var pool: Array = cfg.w25To28Pools[str(w)]
		encounter = pool[floori(roll() * pool.size())]
	elif w == 29:
		encounter = cfg.w29Outpost
	if not encounter.is_empty():
		_mix = encounter
	_pack_bonus = encounter.get("packBonus", 1 if w == 21 else 0)
	_offset = cfg.stages.packOffset * encounter.get("packOffsetMult", 1.0)
	_jitter = cfg.stages.spawnJitter * encounter.get("spawnJitterMult", 1.0)
	_scale = pow(cfg.normalHpGrowth, w - 1) * (phase.hpBase + (w - phase.offset) * phase.hpSlope) * encounter.get("hpMultAdj", 1)
	if w >= cfg.lateHpGrowthSecondStart:
		_scale *= pow(cfg.lateHpGrowthSecond, w - cfg.lateHpGrowthSecondStart + 1)
	elif w >= cfg.lateHpGrowthStart:
		_scale *= pow(cfg.lateHpGrowthFirst, w - cfg.lateHpGrowthStart + 1)
	_sides = ["west", "east", "north"] if w <= 2 else ["west", "east", "north", "south"]
	var base_count := mini(cfg.mobsBaseCap, roundi(cfg.mobsBase + w * cfg.mobsPerWave))
	var count := mini(cfg.mobsFinalCap, roundi(base_count * phase.mobMult * encounter.get("mobMultAdj", 1)))
	duration = snappedf(minf(cfg.durationCap, cfg.durationBase + w * cfg.durationPerWave) * encounter.get("durationMult", 1.0), 0.01)
	if w == 30:
		duration = 12.0
		count = cfg.w30VanguardMobs
		for i in count:
			queue.append({"at": snappedf(0.35 + float(i) / maxi(1, count-1) * 10.5, 0.001), "side": _sides[i % 4], "kind": _mob(i * 2 >= count), "scale": _scale})
	else:
		var s := Data.WAVE.stages
		var first := roundi(count * s.fractionOne)
		var second := clampi(roundi(count * s.fractionTwo), s.quietMin, s.quietMax)
		_packs(first, s.first[0], duration * s.first[1], s.first[2], s.first[3])
		_packs(second, duration * s.second[0], duration * s.second[1], s.second[2], s.second[3])
		_packs(count-first-second, duration * s.third[0], duration * s.third[1], s.third[2], s.third[3])
		if w >= cfg.eliteFirstWave:
			var elites: int = cfg.eliteCountEndgame if w >= cfg.eliteCountLateWave else (cfg.eliteCountLate if w >= cfg.eliteCountIncreasedWave else cfg.eliteCountEarly)
			var scale := pow(cfg.eliteHpGrowth, w - cfg.eliteFirstWave) * float(encounter.get("hpMultAdj", 1) if w == 29 else 1)
			for i in elites:
				queue.append({"at": duration*(0.24 + i*0.24), "side": _sides[i], "kind": "elite", "scale": scale})
	if w % cfg.bossPeriod == 0:
		queue.append({"at": Data.FINAL_BOSS.bossSpawnAt if w == 30 else cfg.bossSpawnAt, "side": "west", "kind": cfg.bossByWave[str(w)], "scale": 1.0})
	queue.sort_custom(func(a, b): return a.at < b.at)

