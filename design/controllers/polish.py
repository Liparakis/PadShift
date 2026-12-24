"""Small replacement surfaces for the controller scans. Dimensions in millimetres."""
import math, bpy
import numpy as np


def turned(name, x, z, profile, square=0):
    """Sweep from the underside up to the face. The first few rows can be rounded squares."""
    n = 96
    angle = np.arange(n) * (2 * np.pi / n)
    u, v = np.cos(angle), np.sin(angle)
    points, faces = [], []
    for j, (r, y) in enumerate(profile):
        scale = r / (u**12 + v**12)**(1/12) if j < square else r
        points.extend(zip(x + scale * u, np.full(n, y), z + scale * v))
        if j:
            for i in range(n):
                a, b = (j-1)*n + i, (j-1)*n + (i+1)%n
                faces.append((a, b, b+n, a+n))
    faces.append(tuple(range(len(points)-n, len(points))))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points, [], faces)
    mesh.shade_smooth()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def joy_buttons():
    turned("Home", 31.24, -22.83, [(3.79, .65), (3.79, -.15), (3.74, -.35), (3.6, -.49),
        (3.45, -.54), (3.28, -.54), (3.15, -.49), (3.06, -.34), (3, -.24), (2.9, -.24),
        (2.82, -.38), (2.73, -.48), (2.6, -.52), (2, -.55), (1, -.56)])
    return turned("Capture", -32.37, -22.91, [(3, .35), (3, -.18), (2.96, -.36), (2.85, -.46),
        (2.7, -.49), (2.48, -.49), (2.15, -.49), (2, -.46), (1.9, -.31), (1.78, -.24), (1.6, -.23)], 6)


def joy_edge(o, shoulder=False):
    """Round the exposed rail where each half meets the grip."""
    import bmesh
    mesh = o.data
    centre = np.mean([v.co.y for v in mesh.vertices])
    # The source has a separate vertex for every corner. Interpolate the
    # original normals along the new cuts so the button sockets stay sharp.
    normals = mesh.attributes.new("original", "FLOAT_VECTOR", "POINT")
    normals.data.foreach_set("vector", np.array([n.vector for n in mesh.corner_normals], "f").ravel())
    bm = bmesh.new()
    bm.from_mesh(mesh)
    end = min((v.co.x for v in bm.verts), key=abs)
    side = np.sign(end)
    for d in (.12, .32, .62, 1, 1.5, 2):
        bmesh.ops.bisect_plane(bm, geom=list(bm.edges)+list(bm.faces)+list(bm.verts),
                               plane_co=(end + side*d, 0, 0), plane_no=(1, 0, 0))
    bm.to_mesh(mesh)
    bm.free()
    n = np.array([v.vector for v in mesh.attributes["original"].data])
    mesh.attributes.remove(mesh.attributes["original"])
    x, y, z = np.array([v.co for v in mesh.vertices]).T
    t = np.maximum(0, 1 - abs(x-end)/2)
    if shoulder:
        # Seen from the front these are only slivers, so they get deeper, and the triggers higher, to have
        # room for their names. Keep the sheet depth, but give the top a curved profile. Transform
        # the normals along with the stretched depth and the new crown.
        trigger = "Trigger" in o.name
        scale = 2.6 if trigger else 3.2
        anchor = y.min() if trigger else centre
        u = (y-y.min()) / np.ptp(y)
        y[:] = anchor + (y-anchor)*scale
        crown = 1.65 * np.clip((44-abs(x))/6, 0, 1)
        z += (6 if trigger else 0) + crown*u*(1-u)
        n[:, 1] = n[:, 1]/scale - n[:, 2]*crown*(1-2*u)/np.ptp(y)
        dy = (.18 if trigger else .65)*(1-2*u)
        dz = np.clip((z-48)*.4, -.6, .6) * (.3 if trigger else 1)
    else:
        dy = .85*np.clip((5-y)/4, -1, 1)
        dz = 1.65*np.clip((z+1)/44, -1, 1)
    y += dy * t**3
    z -= dz * t**3
    n[:, 0] += side * 1.5 * t**2 * (dy*n[:, 1] - dz*n[:, 2])
    mesh.vertices.foreach_set("co", np.column_stack((x, y, z)).astype("f").ravel())
    mesh.update()
    mesh.normals_split_custom_set_from_vertices((n / np.linalg.norm(n, axis=1)[:, None]).tolist())


def relax(mesh, low, high, steps):
    """Fair the top before separating the pieces. Limit shrinkage at the silhouette."""
    p = np.array([v.co for v in mesh.vertices])
    weight = np.clip((p[:, 2] - low) / (high-low), 0, 1)
    edges = np.array([e.vertices for e in mesh.edges])
    i, j = np.concatenate((edges, edges[:,::-1])).T
    keep = weight[i] > 0
    i, j = i[keep], j[keep]
    counts = np.maximum(1, np.bincount(i, minlength=len(p)))
    q = p.copy()
    for _ in range(steps):
        mean = np.array([np.bincount(i, a[j], minlength=len(p)) for a in q.T]).T / counts[:, None]
        delta = (q + mean) / 2 - p
        q = p + delta * np.minimum(1, .44 / np.maximum(.001, np.linalg.norm(delta, axis=1)))[:, None]
    mesh.vertices.foreach_set("co", (p + weight[:, None]*(q-p)).astype("f").ravel())
    mesh.update()


def blend_face(mesh, shape):
    """Blend a fitted surface back into the original at the perimeter."""
    p = np.array([v.co for v in mesh.vertices])
    x, y, z = p.T
    target, weight = shape(x, y, z)
    t = np.clip(weight, 0, 1)
    y += (target-y)*t*t*(3-2*t)
    mesh.vertices.foreach_set("co", p.astype("f").ravel())
    mesh.update()


def guide(x, y, z):
    # The centre panel is very slightly crowned across the three buttons.
    t = np.minimum((24-abs(x))/3, (12-abs(z-24))/4)
    t = np.minimum(t, (z-14)/3 + np.clip((13-abs(x))/4, 0, 1))
    return -40.99 + .0013*x*x - .035*(z-24), t*(y < -36)


class ShoulderNormals:
    """Sample the uncut surface so a Boolean cut can't pull the highlights into the seam."""
    def __init__(self, mesh, low, spread):
        from mathutils.kdtree import KDTree
        self.low, self.spread = low, spread
        faces = [f for f in mesh.polygons if f.center.z > low-5]
        self.tree = KDTree(len(faces))
        for i, f in enumerate(faces): self.tree.insert(f.center, i)
        self.tree.balance()
        self.area = np.array([f.area for f in faces])
        self.normal = np.array([f.normal for f in faces])

    def apply(self, mesh, shoulder):
        p = np.array([v.co for v in mesh.vertices])
        n = np.zeros((len(mesh.loops), 3), 'f')
        mesh.corner_normals.foreach_get("vector", n.ravel())
        index = np.empty(len(n), 'i')
        mesh.loops.foreach_get("vertex_index", index)
        # Use the same estimate for all corners at a point, except on steep cut walls.
        mean = np.zeros_like(p)
        for i in np.flatnonzero(p[:, 2] > self.low):
            near = self.tree.find_range(p[i], 4.5)
            if not near: continue
            _, ids, d = zip(*near)
            w = self.area[list(ids)] * np.exp(-np.square(d)/(self.spread if shoulder else 4.5))
            v = w @ self.normal[list(ids)]
            mean[i] = v / max(np.linalg.norm(v), .00001)
        target = mean[index]
        match = np.sum(n*target, axis=1)
        t = np.clip((match-.35)*2.5, 0, 1) * np.clip((p[index, 2]-self.low)/4, 0, 1)
        n += (target-n)*t[:, None]
        mesh.normals_split_custom_set((n / np.maximum(.001, np.linalg.norm(n, axis=1)[:, None])).tolist())


def cross_seat(x, y, z):
    a, b = x+20.4, z-1.6
    d = np.maximum(np.maximum(abs(a)/.92, abs(b))-11, np.minimum(abs(a)/.92, abs(b))-3.7)
    plane = -20.08 + .033*a - .061*b
    return plane, (1.3-d/3)*(y < plane+.6)


def join(body, detail):
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True); detail.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()


def dish(mesh, drop):
    """Add enough rows to bend the face of the cross without bending its underside."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(mesh)
    for axis in ((1, 0, 0), (0, 1, 0)):
        for distance in range(-9, 10):
            bmesh.ops.bisect_plane(bm, geom=list(bm.verts)+list(bm.edges)+list(bm.faces),
                                   plane_co=(distance, distance, 0), plane_no=axis)
    for v in bm.verts:
        x, y, z = v.co
        t = min(1, math.hypot(x, y)/10)
        if z > 0: v.co.z -= drop * (1-t)**2 * (1+2*t)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()


def switch_face(x, y, z):
    # Planes fitted to the shell around Capture, X and B.
    target, weight = y.copy(), np.zeros_like(y)
    for a, b, depth, dx, dz, r in ((-11.9, 21.5, -20.69, 0, -.04, 5),
                                    (26.7, 21.5, -22.33, -.072, .048, 6.5),
                                    (50.8, 22, -22.01, .117, .013, 6.5)):
        plane = depth + dx*(x-a) + dz*(z-b)
        d = np.hypot(x-a, z-b)
        near = (d < r+2) & (y < plane+.65)
        target[near] = plane[near]
        weight[near] = 1 - (d[near]-r)/2
    return target, weight


def battery_seam(mesh):
    """Continue the curved top panel across the dents ahead of the battery cover."""
    p = np.array([v.co for v in mesh.vertices])
    x, y, z = p.T
    t = np.minimum((14-abs(x))/4, (7-abs(y+27))/4)
    t = np.clip(t, 0, 1)*(z > 38)
    target = 42.9 + .0037*x*x - .013*(y+30)**2
    z += (target-z)*t*t*(3-2*t)
    mesh.vertices.foreach_set("co", p.astype("f").ravel())
    mesh.update()
