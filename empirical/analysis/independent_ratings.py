"""Reproduce the two-phase independent rater study from its archived text labels."""
from pathlib import Path
from collections import defaultdict
import csv
import json
import statistics
import numpy as np
from scipy import stats

ROOT = Path(__file__).resolve().parents[1]
# Human evaluation: retain 20 complete substantive comparisons and both checks passed.
with (ROOT / 'data/llm_pairwise_human_ratings_cleaned.csv').open(encoding='utf-8-sig', newline='') as source:
    human = list(csv.DictReader(source))
groups=defaultdict(list)
for row in human:groups[row['participant_id']].append(row)
valid=[row for group in groups.values() if group[0]['participant_attention_checks_passed']=='2' and sum(x['trial_completion_status']=='complete' and x['is_attention_check']=='0' for x in group)==20 for row in group if row['is_attention_check']=='0' and row['trial_completion_status']=='complete']
human_summary={'n_raters':len({x['participant_id'] for x in valid}),'n_ratings':len(valid),'unique_pairs':len({x['pair_id'] for x in valid}),'plausibility_mean':statistics.mean(float(x['plausibility_later']) for x in valid),'plausibility_5_7_rate':statistics.mean(float(x['plausibility_later'])>=5 for x in valid)}
for dim in ['detail','empathy']:
    prefcol='original_level_of_'+dim
    change=dim+'_later_minus_earlier'
    result={}
    for pref in ['less','more','keep']:
        v=[float(x[change]) for x in valid if x[prefcol]==pref]
        result[pref]={'n':len(v),'mean_change':statistics.mean(v),'direction_match_or_keep_within_one':statistics.mean((x<0 if pref=='less' else x>0 if pref=='more' else abs(x)<=1) for x in v)}
    per=defaultdict(list)
    for x in valid:
        if x[prefcol] in ['less','more']:per[x['participant_id']].append(float(x[change])*(-1 if x[prefcol]=='less' else 1))
    v=[value for values in per.values() for value in values]
    means=[statistics.mean(values) for values in per.values()]
    result['change_request_n']=len(v)
    result['sign_adjusted_pooled_mean']=statistics.mean(v)
    result['one_sided_rater_level_wilcoxon']=float(stats.wilcoxon(means, alternative='greater').pvalue)
    result['unmatched_prior_feedback_n']=sum(x[prefcol]=='' for x in valid)
    rng=np.random.default_rng(1784533045)
    cluster_values=list(per.values())
    boot=[]
    for b in range(10000):
        sample=[value for i in rng.integers(len(cluster_values),size=len(cluster_values)) for value in cluster_values[i]]
        boot.append(statistics.mean(sample))
    result['rater_cluster_bootstrap_95_ci']=np.quantile(boot,[.025,.975]).tolist()
    human_summary[dim]=result


out = ROOT / 'reproduced' / 'independent-ratings.json'
out.parent.mkdir(exist_ok=True, parents=True)
out.write_text(json.dumps(human_summary, indent=2)+'\n', encoding='utf-8')
print(out)
