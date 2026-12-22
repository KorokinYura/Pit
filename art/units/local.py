"""Body-local coordinates: a along the body's right (screen right when standing), b along its up."""
import math


from draw import grid


class Frame:
    def __init__(self, origin, up):
        n = math.hypot(*up) or 1.0
        self.o = origin
        self.u = (up[0] / n, up[1] / n)
        # A standing body is drawn straight up, so features on both sides land on the same pixel rows.
        if abs(math.degrees(math.atan2(self.u[0], -self.u[1]))) < 10:
            self.u = (0.0, -1.0)
        self.r = (-self.u[1], self.u[0])

    @staticmethod
    def of_torso(pose):
        return Frame(pose.pelvis, (pose.neck[0] - pose.pelvis[0], pose.neck[1] - pose.pelvis[1]))

    @staticmethod
    def of_head(pose):
        t = Frame.of_torso(pose)
        return Frame(pose.head, t.u)

    def at(self, a, b):
        return (self.o[0] + a * self.r[0] + b * self.u[0], self.o[1] + a * self.r[1] + b * self.u[1])

    def poly(self, pts):
        return [self.at(a, b) for a, b in pts]

    def coords(self):
        """(a, b) of every pixel center."""
        yy, xx = grid()
        dx, dy = xx - self.o[0], yy - self.o[1]
        return dx * self.r[0] + dy * self.r[1], dx * self.u[0] + dy * self.u[1]
