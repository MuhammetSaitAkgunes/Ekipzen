import { Link } from "react-router";
import { useLeftOutMonths } from "../api/closings";
import type { LeaveOwner } from "../api/leaves";
import { paths } from "../paths";
import { formatMonth } from "../puantaj/month";

/** Kişi, çalıştığı bir ay kapatıldıktan sonra eklenmişse söyler; yoksa bir şey göstermez. */
export function LeftOutNotice(owner: LeaveOwner) {
  const months = useLeftOutMonths(owner).data ?? [];
  if (months.length === 0) return null;
  return (
    <div className="ez-form-warning">
      <p>Bu kişi aşağıdaki aylar kapatıldıktan sonra eklendi ve kapanan ayda yok. Sayılara girmesi için ay geri açılıp yeniden onaylanmalı.</p>
      <ul>
        {months.map((first) => {
          const month = first.slice(0, 7);
          return <li key={first}><Link to={paths.closing(owner.companyId, month)}>{formatMonth(month)}</Link></li>;
        })}
      </ul>
    </div>
  );
}
