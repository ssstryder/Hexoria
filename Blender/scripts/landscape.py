"""Small landscape details in the existing Hexoria palette. Local origin at ground level."""
import math

from meshkit import Kit, TAU


def umbrella_pine(rng, height):
    k = Kit()
    k.cone(6, .055, .038, 0, .74, "trunk")
    for i in range(5):
        a = i * TAU / 5
        x, y = math.cos(a), math.sin(a)
        k.rings([[(x*d + .027*math.cos(j*TAU/4), y*d + .027*math.sin(j*TAU/4), z)
                  for j in range(4)] for d,z in ((0,.39),(.19,.72))], "trunk")
        k.blob(.216, "pine_light" if i % 2 else "pine", .18*x, .18*y, .71 + rng.random()*.09,
               rng=rng, jitter=.10, squash=(1,1,.65))
    k.blob(.28, "pine_light", z=.84, rng=rng, jitter=.08, squash=(1,1,.55))
    return Kit().add(k, scale=height)


def field_wall(x, y, angle, ground, angles, rng):
    """Staggered granite blocks following the slope of a Beira pasture."""
    k = Kit()
    for row, count in enumerate((6, 5, 7)):
        step = .33/count
        for i in range(count):
            u = (i + .5)*step - .165
            z = ground(x + u*math.cos(angle), y + u*math.sin(angle))
            k.box(step*.985, .05-row*.004, .043 if not row else .026,
                  rng.choice(("stone","slate","stone","sandstone")), x=u, z=z-.021+row*.026,
                  rot=angles[i//2] if row == 2 else rng.uniform(-.07,.07), taper=.93)
    return k


def pottery():
    """Corval kiln with whitewashed dome, black firebox and open clay jars."""
    k = Kit()
    k.cone(12,.122,.114,-.02,.105,"clay3")
    k.cone(12,.117,.115,.09,.115,"clay2")
    k.cone(12,.115,.084,.115,.17,"cream")
    k.cone(12,.084,.025,.17,.198,"cream")
    k.box(.068,.025,.073,"wood_dark", y=-.106)
    k.box(.085,.035,.014,"clay2",y=-.107,z=.073)
    k.cone(8,.037,.026,.13,.292,"clay",x=.052,y=.032)
    k.cone(8,.033,.033,.275,.298,"clay2",x=.052,y=.032)
    k.cone(8,.023,.023,.298,.301,"wood_dark",x=.052,y=.032)
    for x,y,size in ((-.155,-.028,1),(-.116,-.113,.78),(.135,-.086,.86)):
        profile = ((.024,0),(.048,.061),(.04,.087),(.023,.1),(.03,.113),(.02,.113),(.018,.089))
        k.rings([[(x+r*size*math.cos(i*TAU/9),y+r*size*math.sin(i*TAU/9),z*size) for i in range(9)]
                 for r,z in profile], "clay2", [.25,.95,.8,.55,1,.85,0], cap_top=False,
                colors=["clay2","clay2","clay","clay2","sandstone","clay3"])
        k.cone(9,.019*size,.019*size,.082*size,.09*size,"wood_dark",x=x,y=y)
    return k


def coastal_arch(rng):
    """Layered ochre sea arch. The opening goes all the way through."""
    k = Kit()
    for side in (-1,1):
        for j,(z,r,s) in enumerate(((-.02,.092,.08),(.092,.08,.063),(.154,.063,.078))):
            k.cone(7,r,s,z,(.092,.154,.217)[j],"sandstone" if j==1 else "clay2",
                   x=side*.128,rot=side*.4, rng=rng if j != 1 else None, jitter=.10)
    for i in range(-4, 5):
        bottom = .169 + .055*math.sqrt(max(0, 1-(i/3)**2))
        k.box(.046,.146,.286-bottom,"sandstone" if i%2 else "dune2",
              x=i*.045,z=bottom,taper=.99)
    k.box(.355,.12,.028,"dune2",z=.285,taper=.87)
    k.box(.195,.1,.036,"sandstone",x=-.059,z=.313,taper=.72)
    return k
