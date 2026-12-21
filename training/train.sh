#!/bin/sh
# Train one generator. Run on the machine set up by setup_pod.sh.
#
#   sh train.sh cyclegan|cut <work dir> <dataset dir> <run name> <epochs at full rate> <epochs of decay> [views per epoch] [NCE weight]
#
# An "epoch" is one pass over the larger of the two image sets, or the given
# number of randomly drawn views if that is smaller. The learning rate is
# constant for the first count of epochs and falls linearly to zero over the
# second. Checkpoints and preview images go to <work dir>/checkpoints/<run name>.
#
# Environment (CUT only):
#   ANTIALIAS=1   blurred down- and upsampling in the generator (see below)
#   STABLE=<w>    weight of the frame-to-frame stability loss (stability.py)
#   RESUME=<n>    carry on from the checkpoints of epoch <n> in the run's folder
set -e
kind="$1"; work="$2"; data="$3"; name="$4"; epochs="$5"; decay="$6"; views="${7:-1000000000}"; nce="${8:-10}"
common="--dataroot $data --name $name --checkpoints_dir $work/checkpoints --dataset_mode buffers --input_nc 9 --output_nc 3 --netG resnet_9blocks --n_epochs $epochs --n_epochs_decay $decay --save_epoch_freq 1 --save_latest_freq 5000 --display_freq 2000 --update_html_freq 2000 --print_freq 500 --num_threads 6 --max_dataset_size $views"
if [ "$kind" = cyclegan ]; then
  cd "$work/cyclegan"
  # The identity loss needs equal channel counts on both sides, so it is off.
  WANDB_MODE=disabled exec "$work/venv/bin/python" train.py $common --model cycle_gan --lambda_identity 0
else
  cd "$work/cut"
  # FastCUT settings (no identity pass, for the same reason), without the
  # flip-equivariance trick: the dataset flips buffers itself, because a
  # flipped view needs its normals mirrored too. The NCE weight sets how hard
  # the output is held to the input: at FastCUT's 10 the generator barely
  # changed the albedo, so lower values are worth trying.
  #
  # By default the generator uses plain strided convolutions, which keeps it
  # identical to the CycleGAN one but leaves a faint grid in the output.
  # ANTIALIAS=1 uses CUT's blurred down- and upsampling instead (export such a
  # generator with export_onnx.py --antialias).
  if [ "${ANTIALIAS:-0}" = 1 ]; then sampling=""; else sampling="--no_antialias --no_antialias_up"; fi
  if [ -n "$RESUME" ]; then resume="--continue_train --epoch $RESUME --epoch_count $((RESUME + 1))"; else resume=""; fi
  exec "$work/venv/bin/python" train.py $common --model cut --nce_idt False --lambda_NCE $nce --lambda_stable "${STABLE:-0}" --flip_equivariance False $sampling $resume --display_id 0
fi
