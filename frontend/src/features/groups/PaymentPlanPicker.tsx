import type { PaymentPlan } from "../../lib/api/groups";
import { PAYMENT_PLANS } from "./labels";

/** Odjednom ili na rate, pri svakom upisu. */
export default function PaymentPlanPicker({
    value,
    onChange,
}: {
    value: PaymentPlan;
    onChange: (plan: PaymentPlan) => void;
}) {
    return (
        <fieldset>
            <legend className="text-sm font-semibold text-zinc-900">Način plaćanja</legend>
            <div className="mt-2 grid gap-3 sm:grid-cols-2">
                {PAYMENT_PLANS.map((option) => {
                    const selected = value === option.value;
                    return (
                        <label
                            key={option.value}
                            className={`flex cursor-pointer items-start gap-3 rounded-xl border p-3 text-sm transition ${selected ? "border-purple-400 bg-purple-50" : "border-zinc-200 bg-white hover:border-purple-200"}`}
                        >
                            <input
                                type="radio"
                                name="payment-plan"
                                value={option.value}
                                checked={selected}
                                onChange={() => onChange(option.value)}
                                className="mt-1 accent-purple-600"
                            />
                            <span>
                                <span className="block font-semibold text-zinc-900">{option.label}</span>
                                <span className="block text-zinc-500">{option.hint}</span>
                            </span>
                        </label>
                    );
                })}
            </div>
            <p className="mt-2 text-xs text-zinc-500">Izbor možeš da promeniš na strani „Moj nalog” dok ništa nije plaćeno.</p>
        </fieldset>
    );
}
