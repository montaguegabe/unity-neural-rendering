"""Export shader buffers for the whole SUNCG dataset in batches.

Launches the standalone data exporter (build it with the Unity menu item
Neural Rendering > Build Data Exporter, or tools/unity.sh BuildExporter) once
per batch of houses, zips the images of each batch and moves the zip to
another folder, for example on an external drive.

    python3 bulk.py --suncg ~/SUNCG --app Builds/SUNCGGen.app --dest /Volumes/Drive

Written for macOS: the exporter is started with "open".
"""

import argparse
import os
import os.path
import random
import string
import time

NUM_HOUSES = 45_622

parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
parser.add_argument("--suncg", required=True, help="SUNCG folder (house, object, room, texture, cameras)")
parser.add_argument("--app", required=True, help="the built exporter, SUNCGGen.app")
parser.add_argument("--dest", required=True, help="folder the batch zips are moved to")
parser.add_argument("--start", type=int, default=0, help="index of the first house")
# The computer this was written on could only store images from around 500 houses at a time
parser.add_argument("--at-a-time", type=int, default=500, help="houses per batch")
args = parser.parse_args()

SUNCG_BASE = os.path.join(os.path.abspath(os.path.expanduser(args.suncg)), '')
APP = os.path.abspath(os.path.expanduser(args.app))
DRIVE_BASE = os.path.join(os.path.abspath(os.path.expanduser(args.dest)), '')

input('WARNING: The SUNCG/output folder is about to be wiped! Press Control-C now if you do not want this to happen!')

def call(cmd, silent=False):
    if not silent:
        print(cmd)
    result = os.system(cmd)
    assert(result == 0)

for batch_idx in range(args.start, NUM_HOUSES, args.at_a_time):

    # Move log to a new place
    random_str = ''.join(random.choice(string.ascii_uppercase + string.digits) for _ in range(8))
    if os.path.isfile(f'{SUNCG_BASE}completed.txt'):
        call(f'mkdir -p "{SUNCG_BASE}record" && mv "{SUNCG_BASE}completed.txt" "{SUNCG_BASE}record/completed_{random_str}.txt"')

    # CLEARS and remakes output directory
    call(f'rm -rf "{SUNCG_BASE}output" && mkdir "{SUNCG_BASE}output"')

    # Set start, end
    end = min(batch_idx + args.at_a_time, NUM_HOUSES)
    with open(f'{SUNCG_BASE}range.txt', 'w') as range_file:
        range_file.write(f'{batch_idx}\n{end}\n')

    # Run the program. The "open" command is specific to OSX so may need to be modified for Linux
    call(f'open "{APP}" --args -suncgPath "{SUNCG_BASE}"')

    # Poll completion
    while not os.path.isfile(f'{SUNCG_BASE}completed.txt'):
        time.sleep(10)

    # Export results
    zip_name = f'batch_{batch_idx}.zip'
    dir_name = f'batch_{batch_idx}'
    call(f'cd "{SUNCG_BASE}" && mv output {dir_name} && zip -r {zip_name} {dir_name} && mv {zip_name} "{DRIVE_BASE}" && rm -rf {dir_name}')
