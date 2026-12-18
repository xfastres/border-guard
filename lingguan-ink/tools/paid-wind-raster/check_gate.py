"""The mechanical proof, native sampling and human judgement are separate."""
def require(ok,msg):
    if not ok: raise ValueError(msg)

def need_natural_cross(r,trace):
    require(r["mute"] and not r["numbers"] and r["raster"]!=trace,"native/explicit mute/no numbers contract")
    require(r["foot_gate"],"both boots and ground/contact anchor not in view")
    require(r["order"]>=0 and r["launch"]>=r["order"] and r["tag_start"]>=r["launch"],"no real manual directed paid-pair tag")
    require(r["samples"]>=5 and r["travel"]>=50 and r["forward"]>=.9*r["travel"],"static or sideways cue, not an outgoing cast")
    require(r["cross_ticks"] and r["paid_heavy"]>0,"no live red outline intersection or HP-paid K")
    living=set(r["living_ids"]);fatal=set(r["fatal_ids"])
    require(not living.intersection(fatal),"same single-volley receipt mislabeled live and fatal")
    return {"pixel_claim":not trace,"living_count":len(living),"fatal_count":len(fatal),"live_gather":len(living)>=2}

def verify_side(a,b,counts):
    require(a["raster"] and b["raster"],"native images cannot be replaced by trace")
    require(a["order"]==b["order"] and a["path"]==b["path"] and a["branch_match"]==b["branch_match"],"mismatched true route before colour comparison")
    require(counts["transforms_equal"] and counts["hero_foot_equal"],"real canvas transforms or poses do not match")
    require(counts["normal"]>=2 and counts["bare"]>=2 and counts["matched"]>=2 and 4*counts["matched"]>=3*counts["bare"],
            "true red outline not retained at same projected probes")
    return True
