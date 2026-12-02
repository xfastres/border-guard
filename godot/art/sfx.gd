extends Node
## Short original plucked-string, bell, and drum cues rendered and cached on first use.
const SAMPLE_RATE := 22050
var cache:Dictionary={}
var players:Array[AudioStreamPlayer]=[]
var next_player:=0
var last_hit_msec:=-1000
var muted:=false

func _ready() -> void:
	# A headless simulation has no audio output. Skip allocating playback voices.
	if DisplayServer.get_name()=="headless":
		return
	for i in 6:
		var voice:=AudioStreamPlayer.new()
		voice.volume_db=-8.0
		add_child(voice)
		players.append(voice)

func play_cue(cue:String) -> void:
	if muted or players.is_empty(): return
	var key:=cue.to_lower()
	match key:
		"tap","ui","equip","card","pick","choose": key="select"
		"shop","purchase": key="buy"
		"wave","battle","wave_start": key="start"
		"ult","ultimate": key="overdrive"
		"victory","clear","wave_clear": key="win"
		"defeat","death": key="lose"
		"breakthrough","level_up","upgrade","fate": key="level"
	if key in ["hit","kill"]:
		var now:=Time.get_ticks_msec()
		if now-last_hit_msec<78: return
		last_hit_msec=now
	if not cache.has(key): cache[key]=_make_cue(key)
	var player:=players[next_player]
	next_player=(next_player+1)%players.size()
	player.stream=cache[key]
	player.play()

func _make_cue(key:String) -> AudioStreamWAV:
	var notes:Array
	var step:=0.08
	var tail:=0.36
	var timbre:="bell"
	match key:
		"buy","select":
			notes=[659.25,880.0] if key=="buy" else [587.33,739.99]
			step=0.046
			tail=0.23
		"start","boss":
			notes=[110.0,146.83,220.0] if key=="start" else [110.0,103.83,73.42]
			step=0.13
			tail=0.42
			timbre="drum"
		"dash","hit","kill":
			notes=[245.0,440.0] if key=="dash" else [240.0]
			timbre="air"
			step=0.035
			tail=0.14
		"overdrive":
			notes=[146.83,220.0,293.66,440.0]
			timbre="gong"
			step=0.048
			tail=0.6
		"win","level":
			notes=[392.0,493.88,587.33,783.99] if key=="win" else [440.0,587.33,739.99,880.0]
			step=0.095
			tail=0.56
		"lose":
			notes=[293.66,246.94,196.0]
			timbre="gong"
			step=0.19
			tail=0.72
		_:
			notes=[740.0]
			tail=0.11
	var duration:=step*(notes.size()-1)+tail
	var frames:=ceili(duration*SAMPLE_RATE)
	var data:=PackedByteArray()
	data.resize(frames*2)
	var noise:=RandomNumberGenerator.new()
	noise.seed=419
	for i in frames:
		var time:=float(i)/SAMPLE_RATE
		var value:=0.0
		for j in notes.size():
			var t:float=time-step*j
			if t<0 or t>tail: continue
			var w:float=t*TAU*float(notes[j])
			var envelope:=minf(t/0.004,1.0)*exp(-5.2*t/tail)
			match timbre:
				"drum":
					value+=envelope*(sin(w+3.2*(1-exp(-t*32)))+0.31*sin(w*1.55)*exp(-t*10))
				"gong":
					value+=envelope*(sin(w)+0.32*sin(w*2.65)*exp(-t*5)+0.13*sin(w*3.78))
				"air":
					value+=envelope*(0.55*sin(w*(1-t*2.7))+0.36*noise.randf_range(-1,1))
				_:
					value+=envelope*(sin(w)+0.38*sin(2.01*w)*exp(-t*14)+0.17*sin(4.21*w)*exp(-t*22))
		data.encode_s16(i*2,roundi(clampf(value*0.30,-1,1)*32767))
	var wav:=AudioStreamWAV.new()
	wav.format=AudioStreamWAV.FORMAT_16_BITS
	wav.mix_rate=SAMPLE_RATE
	wav.data=data
	return wav
