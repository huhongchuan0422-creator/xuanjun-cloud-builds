"""C70 reconstruction controls. Millimetres. X transverse, Y track, Z height."""
from dataclasses import dataclass
@dataclass(frozen=True)
class Section:
    # Explicit dimension plus coordinates relative to the machine rail in the DWG section.
    centre: int = 3050
    wagon_rail: int = -152
    floor: int = 1050
    rim: int = 3142
    girder_bottom: int = 5000
    girder_top: int = 5600
    inner_width: int = 2900
    outer_width: int = 3242
    post_left: int = -950
    post_right: int = 5550
    post_width: int = 400
    @property
    def depth(self): return self.rim-self.floor
    @property
    def overhead(self): return self.girder_bottom-self.rim
    @property
    def transverse_gap(self): return self.post_right-self.post_width/2-self.centre-self.outer_width/2
    @property
    def left_clearance(self): return -self.post_left-self.post_width/2
    def report(self):
        return {'floor above train rail':self.floor-self.wagon_rail,'rim above train rail':self.rim-self.wagon_rail,
                'sidewall depth':self.depth,'rim to girder':self.overhead,'outside to right column':self.transverse_gap,
                'pivot to left column':self.left_clearance}
S=Section()
