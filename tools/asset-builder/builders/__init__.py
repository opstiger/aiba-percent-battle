"""Registry of parametric 3D asset builders."""
from . import ball_rack_builder, basketball_builder, bench_builder, hoop_builder

BUILDERS = {
    "ball_rack": ball_rack_builder.build,
    "basketball": basketball_builder.build,
    "bench": bench_builder.build,
    "hoop": hoop_builder.build,
}
